classdef PointerView < dwarflink.MemoryView
    % A pointer variable. This class itself is used for pointers whose target has no type to access it with:
    % void * and function pointers.
    %
    % Address is the address of the pointer variable, as for every view; TargetAddress is the address that it holds.

    properties (Dependent)
        % The address that the pointer points to, a uint64; 0 is the null pointer. Every access is a transfer.
        TargetAddress
    end

    methods
        function obj = PointerView(memory, address)
            % Initializes the view.
            obj@dwarflink.MemoryView(memory, address, memory.AddressSize);
        end

        function value = get.TargetAddress(obj)
            value = obj.Memory.readAddress(obj.Address);
        end

        function set.TargetAddress(obj, value)
            obj.Memory.writeAddress(obj.Address, value);
        end

        function value = read(obj)
            % Reads TargetAddress.
            value = obj.TargetAddress;
        end

        function write(obj, value)
            % Changes TargetAddress.
            obj.TargetAddress = value;
        end
    end

    methods (Access = protected)
        function memory = getTargetMemory(obj, isTargetConst)
            % The memory to access the target with. That the pointer itself is const does not matter.
            memory = obj.Memory.asWritable();
            if isTargetConst
                memory = memory.asReadOnly();
            end
        end

        function address = getElementAddress(obj, index, elementSize)
            % Reads the pointer and calculates the address of an element, as pointer arithmetic in C.
            target = obj.TargetAddress;
            if target == 0
                error('dwarflink:nullPointer', 'The pointer at 0x%s is null.', dec2hex(obj.Address));
            end
            distance = uint64(abs(index) * elementSize);
            if index < 0
                isOutside = distance > target;
                address = target - distance;
            else
                address = target + distance;
                isOutside = address > intmax('uint64') - 1 || (obj.Size < 8 && address >= bitshift(uint64(1), 8 * obj.Size));
            end
            if isOutside
                error('dwarflink:outOfRange', 'The element %d of the pointer at 0x%s is outside the memory of the target.', index, dec2hex(obj.Address));
            end
        end
    end
end
