classdef ValuePointerView < dwarflink.PointerView
    % A pointer to a number, Boolean, character or enumeration value.

    properties (SetAccess = private)
        % The class of the target, for example 'single'.
        ElementType
    end

    properties (Dependent)
        % The value that the pointer points to, *p in C. Every access takes two transfers: the pointer and the value.
        Target
    end

    properties (Access = private)
        IsTargetConst
    end

    methods
        function obj = ValuePointerView(memory, address, type, isTargetConst)
            % Initializes the view with the class of the target and whether the target is const.
            obj@dwarflink.PointerView(memory, address);
            obj.ElementType = type;
            obj.IsTargetConst = isTargetConst;
        end

        function value = get.Target(obj)
            value = obj.at(0);
        end

        function set.Target(obj, value)
            memory = obj.getTargetMemory(obj.IsTargetConst);
            memory.write(obj.getElementAddress(0, 1), obj.ElementType, value);
        end

        function value = at(obj, index)
            % Reads p[index] in C: the index is 0 for the target itself, not checked, and can be negative.
            address = obj.getElementAddress(index, dwarflink.internal.sizeOf(obj.ElementType));
            value = obj.Memory.read(address, obj.ElementType);
        end

        function view = asArray(obj, length)
            % Returns the data that the pointer points to now as an array with the given number of elements.
            view = dwarflink.ValueArrayView(obj.getTargetMemory(obj.IsTargetConst), obj.getElementAddress(0, 1), obj.ElementType, length);
        end

        function text = readCString(obj, maximumLength, varargin)
            % Reads the string that a character pointer points to, up to its zero byte or maximumLength bytes.
            % A further argument is the encoding; UTF-8 if it is missing.
            dwarflink.internal.checkCharacters(obj.ElementType);
            text = obj.Memory.readCString(obj.getElementAddress(0, 1), maximumLength, varargin{:});
        end
    end
end
