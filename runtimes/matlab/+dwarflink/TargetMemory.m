classdef TargetMemory < handle
    % The memory of a target with its byte order and address size: reads and writes values of the C base types.
    %
    % Every read or write is one transfer. Only a write to a bit field takes two, see writeBitField.
    % Types are named by the numeric classes of MATLAB: 'uint8', 'int16', 'single', ... and 'logical'.

    properties (SetAccess = private)
        % The transport, a dwarflink.MemoryAccess.
        Access

        % Whether the target stores the least significant byte first.
        IsLittleEndian

        % The size of a pointer of the target in bytes.
        AddressSize

        % Whether data that is const in C can be written. This only removes the check on the PC: the write
        % fails or has no effect if the data is in flash and the transport cannot write there, and the
        % firmware does not see the new value where the compiler has put the old one into the code.
        IsConstWritable

        % Whether writes are refused, see asReadOnly.
        IsReadOnly = false
    end

    properties (Access = private)
        % The memory on which asReadOnly was called, and its result.
        Writable = []
        ReadOnly = []
    end

    properties (Constant, Access = private)
        % The transfer size of readCString. Transfers are aligned to it, so that none reaches into memory
        % that does not exist after the end of the string.
        StringChunkSize = 32
    end

    methods
        function obj = TargetMemory(access, isLittleEndian, addressSize, isConstWritable)
            % Initializes the memory with a transport, the byte order, the size of an address and
            % optionally whether const data can be written.
            obj.Access = access;
            obj.IsLittleEndian = isLittleEndian;
            obj.AddressSize = addressSize;
            obj.IsConstWritable = nargin > 3 && isConstWritable;
        end

        function memory = asReadOnly(obj)
            % Returns the same memory without write access, for data that is const in C, or this memory if
            % IsConstWritable is set.
            if obj.IsReadOnly || obj.IsConstWritable
                memory = obj;
                return
            end
            if isempty(obj.ReadOnly)
                obj.ReadOnly = dwarflink.TargetMemory(obj.Access, obj.IsLittleEndian, obj.AddressSize);
                obj.ReadOnly.IsReadOnly = true;
                obj.ReadOnly.Writable = obj;
            end
            memory = obj.ReadOnly;
        end

        function memory = asWritable(obj)
            % Returns the same memory with write access: a pointer in const data can point to data that is not.
            memory = obj;
            if obj.IsReadOnly
                memory = obj.Writable;
            end
        end

        function bytes = readBytes(obj, address, count)
            % Reads consecutive bytes as a uint8 row vector.
            if count == 0
                bytes = zeros(1, 0, 'uint8');
                return
            end
            access = obj.Access;
            bytes = access.read(uint64(address), count);
            if ~isa(bytes, 'uint8') || numel(bytes) ~= count
                error('dwarflink:transport', 'The transport returned %d values of the class ''%s'' instead of %d uint8.', numel(bytes), class(bytes), count);
            end
            bytes = reshape(bytes, 1, []);
        end

        function writeBytes(obj, address, bytes)
            % Writes consecutive bytes.
            obj.checkWritable(address);
            if ~isempty(bytes)
                access = obj.Access;
                access.write(uint64(address), reshape(dwarflink.internal.convert(bytes, 'uint8'), 1, []));
            end
        end

        function value = read(obj, address, type)
            % Reads a value: speed = memory.read(address, 'single').
            value = dwarflink.internal.decode(obj.readBytes(address, dwarflink.internal.sizeOf(type)), type, obj.IsLittleEndian);
        end

        function write(obj, address, type, value)
            % Writes a value: memory.write(address, 'single', 1.5). It must be in the range of the type.
            if numel(value) ~= 1
                error('dwarflink:size', 'The value must be a scalar, but it has %d elements.', numel(value));
            end
            obj.writeArray(address, type, value);
        end

        function values = readArray(obj, address, type, count)
            % Reads consecutive values as a row vector.
            values = dwarflink.internal.decode(obj.readBytes(address, count * dwarflink.internal.sizeOf(type)), type, obj.IsLittleEndian);
        end

        function writeArray(obj, address, type, values)
            % Writes consecutive values.
            obj.writeBytes(address, dwarflink.internal.encode(dwarflink.internal.convert(values, type), obj.IsLittleEndian));
        end

        function value = readAddress(obj, address)
            % Reads the address that a pointer variable holds, as uint64; 0 is the null pointer.
            bytes = zeros(1, 8, 'uint8');
            if obj.IsLittleEndian
                bytes(1:obj.AddressSize) = obj.readBytes(address, obj.AddressSize);
            else
                bytes(9 - obj.AddressSize:8) = obj.readBytes(address, obj.AddressSize);
            end
            value = dwarflink.internal.decode(bytes, 'uint64', obj.IsLittleEndian);
        end

        function writeAddress(obj, address, value)
            % Changes the address that a pointer variable holds.
            value = dwarflink.internal.convert(value, 'uint64');
            bytes = dwarflink.internal.encode(value, true);
            if numel(value) ~= 1 || any(bytes(obj.AddressSize + 1:end))
                error('dwarflink:valueRange', 'The value is not an address of %d bytes.', obj.AddressSize);
            end
            bytes = bytes(1:obj.AddressSize);
            if ~obj.IsLittleEndian
                bytes = fliplr(bytes);
            end
            obj.writeBytes(address, bytes);
        end

        function value = readBitField(obj, address, type, storageSize, leastSignificantBit, bitSize)
            % Reads a bit field; the value is sign-extended if the type is signed.
            %
            % storageSize is the number of storage bytes, leastSignificantBit the position of the lowest bit
            % in the integer that these bytes form in the byte order of the target.
            storage = obj.readBits(address, storageSize);
            field = storage(leastSignificantBit + 1:leastSignificantBit + bitSize);
            bits = zeros(1, 8 * dwarflink.internal.sizeOf(type), 'uint8');
            if type(1) == 'i'
                bits(:) = field(end);
            end
            bits(1:bitSize) = field;
            value = dwarflink.internal.decode(dwarflink.TargetMemory.packBits(bits), type, true);
        end

        function writeBitField(obj, address, type, storageSize, leastSignificantBit, bitSize, value)
            % Writes a bit field and keeps the other bits of its storage bytes.
            %
            % The storage bytes are read, changed and written back. If the firmware changes another bit of
            % these bytes between the two transfers, that change is lost.
            obj.checkWritable(address);
            if numel(value) ~= 1
                error('dwarflink:size', 'The value must be a scalar, but it has %d elements.', numel(value));
            end
            bits = dwarflink.TargetMemory.unpackBits(dwarflink.internal.encode(dwarflink.internal.convert(value, type), true));
            extension = 0;
            if type(1) == 'i'
                extension = bits(bitSize);
            end
            if any(bits(bitSize + 1:end) ~= extension)
                error('dwarflink:valueRange', 'The value %s does not fit into a bit field of %d bits.', num2str(value), bitSize);
            end
            storage = obj.readBits(address, storageSize);
            storage(leastSignificantBit + 1:leastSignificantBit + bitSize) = bits(1:bitSize);
            bytes = dwarflink.TargetMemory.packBits(storage);
            if ~obj.IsLittleEndian
                bytes = fliplr(bytes);
            end
            obj.writeBytes(address, bytes);
        end

        function text = readCString(obj, address, maximumLength, encoding)
            % Reads a string that ends with a zero byte, or after maximumLength bytes.
            %
            % It is read in several short transfers, so that reading stops soon after its end. The encoding
            % is UTF-8, which includes ASCII, if it is not given.
            if nargin < 4
                encoding = 'UTF-8';
            end
            address = uint64(address);
            bytes = zeros(1, 0, 'uint8');
            while numel(bytes) < maximumLength
                start = address + numel(bytes);
                count = min(maximumLength - numel(bytes), obj.StringChunkSize - double(mod(start, obj.StringChunkSize)));
                chunk = obj.readBytes(start, count);
                last = find(chunk == 0, 1);
                if ~isempty(last)
                    bytes = [bytes, chunk(1:last - 1)]; %#ok<AGROW>
                    break
                end
                bytes = [bytes, chunk]; %#ok<AGROW>
            end
            text = '';
            if ~isempty(bytes)
                text = native2unicode(bytes, encoding);
            end
        end

        function block = readBlock(obj, address, size)
            % Copies a part of the memory in one transfer. The result has only these bytes, at the same addresses.
            block = obj.createBlock(address, obj.readBytes(address, size));
        end

        function block = createBlock(obj, address, bytes)
            % Creates a memory with the byte order of this one that has only the given bytes. Const data can
            % be written there, because a struct is written as a whole, including its const members.
            block = dwarflink.TargetMemory(dwarflink.MemoryBlock(address, bytes), obj.IsLittleEndian, obj.AddressSize, true);
        end

        function checkWritable(obj, address)
            % Throws an error if the memory is read-only.
            if obj.IsReadOnly
                error('dwarflink:readOnly', 'The data at 0x%s is const and cannot be written, unless the option for writable const data is set.', dec2hex(uint64(address)));
            end
        end
    end

    methods (Access = private)
        function bits = readBits(obj, address, storageSize)
            % The storage bytes as bits, the lowest first.
            bytes = obj.readBytes(address, storageSize);
            if ~obj.IsLittleEndian
                bytes = fliplr(bytes);
            end
            bits = dwarflink.TargetMemory.unpackBits(bytes);
        end
    end

    methods (Static, Access = private)
        function bits = unpackBits(bytes)
            count = numel(bytes);
            bits = reshape(bitget(repmat(bytes, 8, 1), repmat((1:8).', 1, count)), 1, []);
        end

        function bytes = packBits(bits)
            bytes = uint8((2 .^ (0:7)) * reshape(double(bits), 8, []));
        end
    end
end
