classdef MemoryBlock < dwarflink.MemoryAccess
    % A copy of a range of target memory, from which many values are decoded after one transfer.

    properties (SetAccess = private)
        % The address of the first byte in the memory of the target.
        Address

        % The bytes as a row vector.
        Bytes
    end

    methods
        function obj = MemoryBlock(address, bytes)
            % Initializes the block with its bytes.
            obj.Address = uint64(address);
            obj.Bytes = bytes;
        end

        function bytes = read(obj, address, count)
            % Copies bytes from the block.
            first = obj.getOffset(address, count);
            bytes = obj.Bytes(first + 1:first + count);
        end

        function write(obj, address, bytes)
            % Changes bytes of the block.
            first = obj.getOffset(address, numel(bytes));
            obj.Bytes(first + 1:first + numel(bytes)) = bytes;
        end
    end

    methods (Access = private)
        function offset = getOffset(obj, address, count)
            % Integers of MATLAB saturate, so the order must be checked before the subtraction.
            offset = double(address - obj.Address);
            if address < obj.Address || offset + count > numel(obj.Bytes)
                error('dwarflink:outOfRange', 'The %d bytes at 0x%s are outside the block of %d bytes at 0x%s.', ...
                    count, dec2hex(address), numel(obj.Bytes), dec2hex(obj.Address));
            end
        end
    end
end
