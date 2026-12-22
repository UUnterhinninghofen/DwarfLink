classdef EmulatedFirmware < dwarflink.MemoryAccess
    % The memory of a test firmware that runs in an emulator (tools/prototype/rpc/serve.py). Only for Octave.

    properties (Access = private)
        Input
        Output
        Process
    end

    methods
        function obj = EmulatedFirmware(python, script, elf, cpu)
            % Starts the firmware.
            [obj.Input, obj.Output, obj.Process] = popen2(python, {script, elf, cpu});
        end

        function bytes = read(obj, address, count)
            obj.send('R', address, count, zeros(1, 0, 'uint8'));
            bytes = obj.receive(count);
        end

        function write(obj, address, bytes)
            obj.send('W', address, numel(bytes), bytes);
            obj.receive(1);
        end

        function stop(obj)
            % Stops the firmware.
            fclose(obj.Input);
            waitpid(obj.Process);
            fclose(obj.Output);
        end
    end

    methods (Access = private)
        function send(obj, kind, address, count, bytes)
            fwrite(obj.Input, [uint8(kind), typecast(uint32([address, count]), 'uint8'), bytes], 'uint8');
            fflush(obj.Input);
        end

        function bytes = receive(obj, count)
            % The pipe does not block.
            bytes = zeros(1, 0, 'uint8');
            start = tic();
            while numel(bytes) < count
                part = fread(obj.Output, count - numel(bytes), '*uint8');
                fclear(obj.Output);
                bytes = [bytes, reshape(part, 1, [])]; %#ok<AGROW>
                if isempty(part)
                    if toc(start) > 60
                        error('check:emulator', 'The emulator does not answer.');
                    end
                    pause(0.0005);
                end
            end
        end
    end
end
