classdef GdbServerAccess < dwarflink.MemoryAccess
    % The memory of a running Linux program through gdbserver, for example of a program in WSL from MATLAB in Windows:
    %
    %   gdbserver :3333 ./program                             (in Linux)
    %   link = dwarflink.GdbServerAccess('127.0.0.1', 3333);  (in MATLAB)
    %
    % The program keeps running while its memory is read and written. gdbserver starts it halted; the constructor lets
    % it run. When the object is deleted, the program goes on, and a new object can connect. gdbserver serves one
    % connection at a time. The program must be linked with -no-pie, so that it is at the addresses of the ELF file.
    %
    % Debug probes are not supported: this class needs the non-stop mode of the GDB remote protocol, in which
    % gdbserver accesses memory without halting the program, and which OpenOCD, for example, does not have.
    %
    % It needs MATLAB R2020b or later, or Octave with the package instrument-control loaded.
    %
    % Errors have one of these identifiers:
    %
    %   dwarflink:gdb:noAnswer      gdbserver does not answer in time, for example because an earlier connection is open
    %   dwarflink:gdb:notSupported  the server refuses a request that this class needs
    %   dwarflink:gdb:positionIndependent  the program is not linked with -no-pie
    %   dwarflink:gdb:memory        the program has no memory at the address
    %   dwarflink:gdb:ended         the program has ended

    % The protocol: https://sourceware.org/gdb/current/onlinedocs/gdb.html/Remote-Protocol.html

    properties
        % How long to wait for an answer, in seconds.
        Timeout = 5
    end

    properties (Access = private)
        % The connection, a tcpclient.
        Client

        % Received characters that do not form a complete packet yet.
        Buffer = ''

        % True from the request to its answer. It stays true if the user interrupts MATLAB in between.
        IsWaiting = false

        % The last notification that a thread has stopped; empty if there is none.
        Stop = ''

        % Why the program no longer runs; empty while it does.
        EndReason = ''

        % The largest number of bytes that one request can read or write.
        MaximumCount = 128
    end

    properties (Constant, Access = private)
        % The numbers of signals in GDB: all known ones except SIGTRAP (5), which gdbserver itself needs.
        PassedSignals = [1:4, 6:151]

        % For this time, in seconds, the PC waits for an answer without a pause: most answers come at once.
        TimeWithoutPause = 0.02
    end

    methods
        function obj = GdbServerAccess(host, port)
            % Connects to gdbserver and lets the program run. The default is port 3333 of this computer.
            if nargin < 1
                host = '127.0.0.1';
            end
            if nargin < 2
                port = 3333;
            end
            obj.Client = tcpclient(host, port);
            obj.start();
        end

        function delete(obj)
            % Closes the connection. The program goes on.
            obj.Client = [];
        end

        function bytes = read(obj, address, count)
            % Reads consecutive bytes.
            bytes = zeros(1, count, 'uint8');
            for first = 0:obj.MaximumCount:count - 1
                size = min(obj.MaximumCount, count - first);
                reply = obj.request(sprintf('m%s,%x', obj.formatAddress(address, first), size));
                if numel(reply) ~= 2 * size
                    error('dwarflink:gdb:memory', 'The %d bytes at 0x%s cannot be read (%s).', size, obj.formatAddress(address, first), reply);
                end
                bytes(first + 1:first + size) = obj.fromHex(reply);
            end
        end

        function write(obj, address, bytes)
            % Writes consecutive bytes.
            for first = 0:obj.MaximumCount:numel(bytes) - 1
                part = bytes(first + 1:min(first + obj.MaximumCount, numel(bytes)));
                reply = obj.request(sprintf('M%s,%x:%s', obj.formatAddress(address, first), numel(part), sprintf('%02x', part)));
                if ~strcmp(reply, 'OK')
                    error('dwarflink:gdb:memory', 'The %d bytes at 0x%s cannot be written (%s).', numel(part), obj.formatAddress(address, first), reply);
                end
            end
        end
    end

    methods (Access = private)
        function start(obj)
            % Prepares the connection and lets the program run.
            obj.requireOk('QStartNoAckMode');
            obj.send('+'); % the last acknowledgment
            features = regexp(obj.exchange('qSupported'), 'PacketSize=([0-9a-fA-F]+)', 'tokens', 'once');
            if ~isempty(features)
                % A byte has two digits. The rest is for the command, the address and the length.
                obj.MaximumCount = max(1, floor((hex2dec(features{1}) - 64) / 2));
            end
            obj.requireOk('QNonStop:1');

            % Signals go to the program as without gdbserver, instead of stopping it.
            obj.requireOk(['QPassSignals:', strjoin(arrayfun(@(signal) sprintf('%x', signal), obj.PassedSignals, 'UniformOutput', false), ';')]);

            % Memory can be accessed after a thread has been selected.
            stop = obj.exchange('?');
            threads = regexp(obj.exchange('qfThreadInfo'), '^m([0-9a-f]+)', 'tokens', 'once');
            if isempty(threads)
                obj.EndReason = 'gdbserver has no running program';
                obj.checkRunning();
            end
            obj.requireOk(['Hg', threads{1}]);
            obj.checkAddresses();
            if ~strcmp(stop, 'OK') % OK: no thread is stopped, because an earlier connection let the program run
                obj.resume(stop);
            end
            obj.checkRunning();
        end

        function reply = request(obj, packet)
            % Sends a request while the program runs. If it has stopped in the meantime, it is resumed.
            obj.checkRunning();
            reply = obj.exchange(packet);
            while ~isempty(obj.Stop)
                stop = obj.Stop;
                obj.Stop = '';
                obj.resume(stop);
            end
            obj.checkRunning();
        end

        function resume(obj, stop)
            % Lets all stopped threads run. gdbserver reports the first one, and the others when it is asked with vStopped.
            commands = {};
            while ~strcmp(stop, 'OK')
                if any(stop(1) == 'WX')
                    % W: exit code, X: signal
                    names = struct('W', 'exit code', 'X', 'signal');
                    obj.EndReason = sprintf('%s %d', names.(stop(1)), hex2dec(stop(2:3)));
                elseif stop(1) == 'T'
                    thread = regexp(stop, 'thread:([0-9a-f]+)', 'tokens', 'once');
                    signal = stop(2:3);
                    if any(strcmp(signal, {'00', '05'})) % connected, or a breakpoint in the code
                        commands{end + 1} = ['vCont;c:', thread{1}]; %#ok<AGROW>
                    else
                        commands{end + 1} = ['vCont;C', signal, ':', thread{1}]; %#ok<AGROW>
                    end
                end
                stop = obj.exchange('vStopped');
            end
            for k = 1:numel(commands)
                obj.requireOk(commands{k});
            end
        end

        function checkRunning(obj)
            if ~isempty(obj.EndReason)
                error('dwarflink:gdb:ended', 'The program has ended (%s).', obj.EndReason);
            end
        end

        function checkAddresses(obj)
            % Fails if Linux has loaded the program at other addresses than those in the ELF file.
            reply = obj.exchange('qXfer:auxv:read::0,400');
            if isempty(reply) || ~any(reply(1) == 'lm')
                return
            end

            % Pairs of a type and a value (getauxval(3)). '}' marks a character that was changed by exclusive or with 32.
            isEscape = reply == '}';
            data = uint8(reply);
            changed = find(isEscape) + 1;
            data(changed) = bitxor(data(changed), uint8(32));
            data(isEscape) = [];
            data = data(2:end);

            % The first type is below 256; with 64 bits, zeros follow it up to the value.
            wordSize = 8;
            for candidate = [8, 4]
                words = double(typecast(data(1:floor(numel(data) / candidate) * candidate), sprintf('uint%d', 8 * candidate)));
                words = words(1:2 * floor(numel(words) / 2));
                types = words(1:2:end);
                headerSize = words(find(types == 4, 1) * 2); % AT_PHENT
                if isequal(headerSize, 56) || isequal(headerSize, 32)
                    wordSize = candidate;
                    break
                end
            end
            programHeaders = words(find(types == 3, 1) * 2); % AT_PHDR
            if isempty(programHeaders)
                return
            end

            % The program headers follow the ELF header, whose field e_type is 3 (ET_DYN) for such programs.
            fileHeaderSize = 64;
            if wordSize == 4
                fileHeaderSize = 52;
            end
            header = obj.exchange(sprintf('m%x,12', uint64(programHeaders - fileHeaderSize)));
            if strncmp(header, '7f454c46', 8) && strcmp(header(33:36), '0300')
                error('dwarflink:gdb:positionIndependent', ...
                    'The program is position independent, so its variables are not at the addresses of the ELF file. Link it with -no-pie.');
            end
        end

        function requireOk(obj, packet)
            reply = obj.exchange(packet);
            if ~strcmp(reply, 'OK')
                error('dwarflink:gdb:notSupported', 'The server refuses the request %s (%s).', strtok(packet, ':;'), reply);
            end
        end

        function reply = exchange(obj, packet)
            % Sends a packet and waits for the answer.
            if obj.IsWaiting
                % The answer to an interrupted request must not be taken for that to this one.
                obj.receive();
            end
            obj.IsWaiting = true;
            obj.send(sprintf('$%s#%02x', packet, mod(sum(double(packet)), 256)));
            reply = obj.receive();
        end

        function send(obj, text)
            write(obj.Client, uint8(text));
        end

        function reply = receive(obj)
            % Waits for an answer: $<data>#<checksum>. The checksum is not needed, because TCP has its own.
            start = tic();
            while true
                last = find(obj.Buffer == '#', 1);
                if ~isempty(last) && numel(obj.Buffer) >= last + 2
                    first = find(obj.Buffer(1:last) == '$' | obj.Buffer(1:last) == '%', 1); % skips acknowledgments
                    kind = obj.Buffer(first);
                    reply = obj.expand(obj.Buffer(first + 1:last - 1));
                    obj.Buffer = obj.Buffer(last + 3:end);
                    if kind == '$'
                        obj.IsWaiting = false;
                        return
                    elseif strncmp(reply, 'Stop:', 5)
                        obj.Stop = reply(6:end);
                    end
                    continue
                end

                % Checked before looking for data, so that a long pause of the PC is no timeout.
                time = toc(start);
                count = obj.Client.NumBytesAvailable;
                if count > 0
                    obj.Buffer = [obj.Buffer, char(reshape(read(obj.Client, count), 1, []))];
                elseif time > obj.Timeout
                    error('dwarflink:gdb:noAnswer', 'gdbserver does not answer within %g s. Is an earlier connection still open? Close it with delete(link) or clear.', obj.Timeout);
                elseif time > obj.TimeWithoutPause
                    pause(0.001);
                end
            end
        end
    end

    methods (Static, Access = private)
        function text = formatAddress(address, offset)
            text = sprintf('%x', uint64(address) + uint64(offset));
        end

        function bytes = fromHex(text)
            digits = double(lower(text)) - '0';
            digits(digits > 9) = digits(digits > 9) - 39; % 'a' - '0' is 49
            bytes = uint8(16 * digits(1:2:end) + digits(2:2:end));
        end

        function text = expand(text)
            % Run-length encoding: after a character, '*' and a character with the code n + 29 stand for n repetitions.
            stars = find(text == '*');
            counts = ones(1, numel(text));
            previous = -1;
            for star = stars
                if star ~= previous + 1 % otherwise '*' is the number of repetitions
                    counts(star - 1) = double(text(star + 1)) - 28;
                    counts([star, star + 1]) = 0;
                    previous = star;
                end
            end
            text = repelem(text, counts);
        end
    end
end
