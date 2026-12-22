classdef VariableGroup < handle
    % Base class of the generated classes whose properties are variables: the firmware, compile units, functions.

    properties (SetAccess = private, Hidden)
        % The memory with the variables, a dwarflink.TargetMemory.
        Memory
    end

    methods
        function obj = VariableGroup(memory)
            % Initializes the group.
            obj.Memory = memory;
        end
    end

    methods (Static, Hidden)
        function checkGroup(value, name)
            % Allows only the assignment of a group to itself, which MATLAB can do at the end of
            % fw.Main.Counter = 1; for generated code.
            if ~isa(value, name)
                error('dwarflink:value', 'A group of variables or functions cannot be assigned.');
            end
        end
    end
end
