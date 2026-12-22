classdef RemoteCaller < handle
    % Calls functions of the firmware through its RPC server (runtimes/c/dwarflink_rpc.h).
    %
    % The server has a mailbox in the memory of the target. The caller writes the arguments, in the layout
    % that the calling convention of the target requires, and a request number; the server makes the call and
    % answers with the same number. Only one PC at a time can use a server.
    %
    % A failed call throws an error with one of these identifiers:
    %
    %   dwarflink:rpc:noServer      there is no RPC server at the expected address, or it does not fit
    %   dwarflink:rpc:busy          an earlier call, which ended with a timeout, is still running
    %   dwarflink:rpc:tooMuchData   the arguments need more space than the buffer of the server has
    %   dwarflink:rpc:notStarted    the server did not start the call in time: the firmware does not poll
    %   dwarflink:rpc:notReturned   the function did not return in time
    %   dwarflink:rpc:targetReset   the target was reset during the call
    %   dwarflink:rpc:rejected      the server refused the call

    properties
        % How long to wait for a function to return, in seconds. A function that takes longer goes on
        % running; until it returns, further calls fail with dwarflink:rpc:busy.
        Timeout = 1
    end

    properties (SetAccess = private)
        % The memory of the target, a dwarflink.TargetMemory.
        Memory

        % The address of the mailbox, a variable of the type dwarflink_rpc_server_t.
        Address

        % The size of the registers in the mailbox in bytes.
        RegistersSize
    end

    properties (Access = private)
        BufferSize = -1
    end

    properties (Constant, Access = private)
        % The layout of dwarflink_rpc_server_t, version 1.
        BufferSizeOffset = 4
        VersionOffset = 6
        RequestOffset = 8
        StatusOffset = 10
        FunctionOffset = 12
        RegistersOffset = 24
        Magic = uint32(1347570756) % 'DLRP'
        Version = 1
        StatusIdle = uint8(0)
        StatusRunning = uint8(1)
        StatusDone = uint8(2)

        % Most functions return at once; only then does the PC wait between two looks at the answer.
        PollsWithoutPause = 20
    end

    methods
        function obj = RemoteCaller(memory, address, registersSize)
            % Initializes the caller, without a transfer.
            obj.Memory = memory;
            obj.Address = uint64(address);
            obj.RegistersSize = registersSize;
        end

        function call = prepare(obj, name, address, stackSize, returnedSize)
            % Starts to describe a call; for generated code. The result is a dwarflink.RemoteCall.
            if obj.BufferSize < 0
                obj.BufferSize = obj.readBufferSize();
            end
            call = dwarflink.RemoteCall(obj, name, address, stackSize, returnedSize, obj.BufferSize);
        end
    end

    methods (Hidden)
        function address = getFrameAddress(obj)
            % The address of the frame: the registers and the buffer that follows them.
            address = obj.Address + obj.RegistersOffset;
        end

        function frame = execute(obj, name, address, stackSize, frame)
            % Executes a call. frame is the used part of the frame; the result has the values after the call.
            memory = obj.Memory;
            numbers = memory.readBytes(obj.Address + obj.RequestOffset, 2);
            if numbers(1) ~= numbers(2)
                error('dwarflink:rpc:busy', '''%s'' cannot be called, because an earlier call has not returned yet.', name);
            end

            request = uint8(mod(double(numbers(2)) + 1, 256));
            header = zeros(1, obj.RegistersOffset - obj.FunctionOffset, 'uint8');
            header(1:8) = dwarflink.internal.encode(uint32([address, stackSize]), memory.IsLittleEndian);
            memory.write(obj.Address + obj.StatusOffset, 'uint8', obj.StatusIdle);
            memory.writeBytes(obj.Address + obj.FunctionOffset, [header, frame]);
            memory.write(obj.Address + obj.RequestOffset, 'uint8', request); % last: this starts the call
            obj.waitForAnswer(name, request);
            frame = memory.readBytes(obj.getFrameAddress(), numel(frame));
        end
    end

    methods (Access = private)
        function waitForAnswer(obj, name, request)
            start = tic();
            poll = 0;
            while true
                % Checked before the transfer, so that the answer is looked at once more after a long pause of the PC.
                isLate = toc(start) > obj.Timeout;
                state = obj.Memory.readBytes(obj.Address + obj.RequestOffset, 3);
                if state(1) ~= request
                    error('dwarflink:rpc:targetReset', 'The target was reset during the call of ''%s''.', name);
                end
                if state(2) == request
                    if state(3) ~= obj.StatusDone
                        error('dwarflink:rpc:rejected', 'The RPC server rejected the call of ''%s''.', name);
                    end
                    return
                end
                if isLate && state(3) == obj.StatusRunning
                    error('dwarflink:rpc:notReturned', '''%s'' did not return within %g s. It is still running.', name, obj.Timeout);
                elseif isLate
                    error('dwarflink:rpc:notStarted', 'The RPC server did not start the call of ''%s'' within %g s. Does the firmware call dwarflink_rpc_poll?', name, obj.Timeout);
                end
                poll = poll + 1;
                if poll > obj.PollsWithoutPause
                    pause(0.001);
                end
            end
        end

        function size = readBufferSize(obj)
            header = obj.Memory.readBlock(obj.Address, obj.RequestOffset);
            if header.read(obj.Address, 'uint32') ~= obj.Magic
                error('dwarflink:rpc:noServer', 'There is no RPC server at 0x%s. Is the firmware running, and is it the one that the code was generated for?', dec2hex(obj.Address));
            end
            version = header.read(obj.Address + obj.VersionOffset, 'uint8');
            if version ~= obj.Version
                error('dwarflink:rpc:noServer', 'The RPC server has version %d, but this runtime needs version %d.', version, obj.Version);
            end
            size = double(header.read(obj.Address + obj.BufferSizeOffset, 'uint16'));
        end
    end
end
