classdef RemoteCall < handle
    % One call of a function of the firmware: takes the arguments, executes the call and gives the result. For generated code.
    %
    % Offsets are those of the frame: the argument registers, then the stack arguments, then the data that
    % pointers refer to. The generator calculates them from the calling convention of the target.

    properties (SetAccess = private)
        % A copy of the frame, at its addresses in the target: from it a result is decoded after execute.
        Memory

        % The address of a result that the function writes to memory.
        ReturnedAddress = uint64(0)
    end

    properties (Access = private)
        Caller
        Name
        FunctionAddress
        StackSize
        FrameSize
        UsedSize

        % The arrays that are copied back: offset of the pointer, address, class or function that creates a
        % view, size of an element, size of the array.
        Copies = cell(0, 5)
    end

    methods
        function obj = RemoteCall(caller, name, address, stackSize, returnedSize, bufferSize)
            % Initializes the call; use dwarflink.RemoteCaller.prepare.
            obj.Caller = caller;
            obj.Name = name;
            obj.FunctionAddress = address;
            obj.StackSize = stackSize;
            obj.FrameSize = caller.RegistersSize + bufferSize;
            obj.Memory = caller.Memory.createBlock(caller.getFrameAddress(), zeros(1, obj.FrameSize, 'uint8'));
            obj.UsedSize = caller.RegistersSize;
            obj.reserve(stackSize);
            if returnedSize > 0
                % The function gets the address for its result as a hidden first argument.
                obj.ReturnedAddress = obj.reserve(returnedSize);
                obj.Memory.writeAddress(caller.getFrameAddress(), obj.ReturnedAddress);
            end
        end

        function address = getAddress(obj, offset)
            % Calculates the address of an offset in the frame.
            address = obj.Caller.getFrameAddress() + offset;
        end

        function pass(obj, offset, value, type)
            % Passes a number, Boolean, character or enumeration value.
            value = dwarflink.internal.convert(value, type);
            if dwarflink.internal.sizeOf(type) < 4
                % The caller extends small integers to a register.
                if type(1) == 'i'
                    type = 'int32';
                else
                    type = 'uint32';
                end
            end
            obj.Memory.write(obj.getAddress(offset), type, value);
        end

        function passAddress(obj, offset, argument)
            % Passes an address: a number, dwarflink.At, or the view of data that is not a pointer.
            if isa(argument, 'dwarflink.PointerView')
                error('dwarflink:value', 'Pass the Address of the pointer variable or its TargetAddress.');
            end
            obj.Memory.writeAddress(obj.getAddress(offset), dwarflink.RemoteCall.getArgumentAddress(argument));
        end

        function passStruct(obj, offsets, lengths, value, size, createView)
            % Passes a struct or union by value; it can be split between registers and stack.
            block = obj.Memory.createBlock(0, zeros(1, size, 'uint8'));
            write(createView(block, 0), value);
            start = 0;
            for k = 1:numel(offsets)
                obj.Memory.writeBytes(obj.getAddress(offsets(k)), block.readBytes(start, lengths(k)));
                start = start + lengths(k);
            end
        end

        function passPointer(obj, offset, argument, type, isTargetConst)
            % Passes a pointer to numbers, Booleans, characters or enumeration values.
            %
            % The argument is an array or a text, which is copied to the target, or the place of data in
            % the target: a view or dwarflink.At. An empty array is the null pointer.
            if dwarflink.RemoteCall.isText(argument)
                dwarflink.internal.checkCharacters(type);
                argument = [unicode2native(char(argument), 'UTF-8'), uint8(0)];
                if strcmp(type, 'int8')
                    argument = typecast(argument, 'int8');
                end
            elseif dwarflink.RemoteCall.isPlace(argument)
                obj.Memory.writeAddress(obj.getAddress(offset), dwarflink.RemoteCall.getArgumentAddress(argument));
                return
            end
            size = dwarflink.internal.sizeOf(type);
            address = obj.reserve(size * numel(argument));
            obj.Memory.writeArray(address, type, argument);
            obj.finishPointer(offset, address, argument, type, size, isTargetConst);
        end

        function passStructPointer(obj, offset, argument, size, createView, isTargetConst)
            % Passes a pointer to structs or unions: a struct array, or the place of data as for passPointer.
            if dwarflink.RemoteCall.isPlace(argument)
                obj.Memory.writeAddress(obj.getAddress(offset), dwarflink.RemoteCall.getArgumentAddress(argument));
                return
            end
            address = obj.reserve(size * numel(argument));
            for k = 1:numel(argument)
                write(createView(obj.Memory, address + (k - 1) * size), argument(k));
            end
            obj.finishPointer(offset, address, argument, createView, size, isTargetConst);
        end

        function execute(obj)
            % Calls the function and waits until it returns.
            address = obj.getAddress(0);
            frame = obj.Memory.readBytes(address, obj.UsedSize);
            obj.Memory.writeBytes(address, obj.Caller.execute(obj.Name, obj.FunctionAddress, obj.StackSize, frame));
        end

        function argument = getChanged(obj, offset, argument)
            % Returns the data that was passed for a pointer with the changes of the function. For a pointer
            % to data in the target the result is the argument itself.
            for k = 1:size(obj.Copies, 1)
                if obj.Copies{k, 1} == offset
                    [address, type, elementSize, shape] = obj.Copies{k, 2:5};
                    if ischar(type)
                        argument = reshape(obj.Memory.readArray(address, type, prod(shape)), shape);
                    else
                        for n = 1:prod(shape)
                            argument(n) = read(type(obj.Memory, address + (n - 1) * elementSize));
                        end
                    end
                end
            end
        end
    end

    methods (Access = private)
        function finishPointer(obj, offset, address, argument, type, elementSize, isTargetConst)
            obj.Memory.writeAddress(obj.getAddress(offset), address);
            if ~isTargetConst
                obj.Copies(end + 1, :) = {offset, address, type, elementSize, size(argument)};
            end
        end

        function address = reserve(obj, size)
            % Reserves a part of the buffer, aligned to 8 bytes.
            start = ceil(obj.UsedSize / 8) * 8;
            if start + size > obj.FrameSize
                error('dwarflink:rpc:tooMuchData', ...
                    'The call of ''%s'' needs more than the %d bytes that the RPC server has for data. Increase DWARFLINK_RPC_BUFFER_SIZE in the firmware.', ...
                    obj.Name, obj.FrameSize - obj.Caller.RegistersSize);
            end
            obj.UsedSize = start + size;
            address = obj.getAddress(start);
        end
    end

    methods (Static, Access = private)
        function result = isText(argument)
            result = ischar(argument) || isa(argument, 'string');
        end

        function result = isPlace(argument)
            result = isa(argument, 'dwarflink.MemoryView') || isa(argument, 'dwarflink.At') || isempty(argument);
        end

        function address = getArgumentAddress(argument)
            if isa(argument, 'dwarflink.PointerView')
                address = argument.TargetAddress;
            elseif isa(argument, 'dwarflink.MemoryView') || isa(argument, 'dwarflink.At')
                address = argument.Address;
            elseif isempty(argument)
                address = uint64(0);
            else
                address = argument;
            end
        end
    end
end
