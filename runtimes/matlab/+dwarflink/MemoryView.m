classdef MemoryView < handle
    % Data at a fixed address in the memory of a target. A view holds no data: every access is a transfer.

    properties (SetAccess = private)
        % The address of the first byte of the data, a uint64.
        Address

        % The size of the data in bytes, as sizeof in C.
        Size
    end

    properties (SetAccess = private, Hidden)
        % The memory that contains the data, a dwarflink.TargetMemory.
        Memory
    end

    methods
        function obj = MemoryView(memory, address, size)
            % Initializes the view. The memory is from asReadOnly if the data is const.
            obj.Memory = memory;
            obj.Address = uint64(address);
            obj.Size = size;
        end

        function bytes = readRaw(obj)
            % Reads the bytes of the data in one transfer, in the order of their addresses.
            bytes = obj.Memory.readBytes(obj.Address, obj.Size);
        end

        function writeRaw(obj, bytes)
            % Writes the bytes of the data in one transfer: exactly Size bytes.
            if numel(bytes) ~= obj.Size
                error('dwarflink:size', 'There are %d bytes instead of %d.', numel(bytes), obj.Size);
            end
            obj.Memory.writeBytes(obj.Address, bytes);
        end
    end

    methods (Hidden)
        function assign(obj, value)
            % Writes a value that is assigned to the property with this view; for generated code.
            % Call it as assign(view, value): ismethod, which the subsref of the arrays uses, does not know hidden methods.
            %
            % fw.Motor.Speed = 1 can end with an assignment of the view fw.Motor to itself, which does
            % nothing. The view of other data is read, so that fw.Motors(1) = fw.Motor copies the data.
            if isa(value, 'dwarflink.MemoryView')
                if ~strcmp(class(value), class(obj))
                    error('dwarflink:value', 'Data of the type %s cannot be assigned to data of the type %s.', class(value), class(obj));
                end
                if value.Address == obj.Address
                    return
                end
            end
            if ~ismethod(obj, 'write')
                error('dwarflink:value', 'Structs can only be read and written as a whole if the setting ''generateSnapshots'' is true.');
            end
            if isa(value, 'dwarflink.MemoryView')
                value = read(value);
            end
            write(obj, value);
        end
    end
end
