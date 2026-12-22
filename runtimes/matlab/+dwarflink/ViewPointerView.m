classdef ViewPointerView < dwarflink.PointerView
    % A pointer to data that has a view: a struct, an array or another pointer.

    properties (Dependent)
        % The view of the data that the pointer points to now, *p in C. Reads the pointer in one transfer.
        % fw.PidPtr.Target.Kp is pid_ptr->kp.
        Target
    end

    properties (Access = private)
        ElementSize
        CreateElement
        IsTargetConst
    end

    methods
        function obj = ViewPointerView(memory, address, elementSize, createElement, isTargetConst)
            % Initializes the view with the size of the target, the function that creates its view from
            % memory and address, and whether it is const.
            obj@dwarflink.PointerView(memory, address);
            obj.ElementSize = elementSize;
            obj.CreateElement = createElement;
            obj.IsTargetConst = isTargetConst;
        end

        function view = get.Target(obj)
            view = obj.at(0);
        end

        function set.Target(obj, value)
            view = obj.at(0);
            assign(view, value);
        end

        function view = at(obj, index)
            % Returns the view of p[index] in C: the index is 0 for the target itself, not checked, and can be negative.
            create = obj.CreateElement;
            view = create(obj.getTargetMemory(obj.IsTargetConst), obj.getElementAddress(index, obj.ElementSize));
        end

        function view = asArray(obj, length)
            % Returns the data that the pointer points to now as an array with the given number of elements.
            view = dwarflink.ViewArrayView(obj.getTargetMemory(obj.IsTargetConst), obj.getElementAddress(0, 1), length, obj.ElementSize, obj.CreateElement);
        end
    end
end
