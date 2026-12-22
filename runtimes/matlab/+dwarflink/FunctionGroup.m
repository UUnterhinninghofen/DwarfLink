classdef FunctionGroup < handle
    % Base class of the generated class whose methods are the functions of the firmware.

    properties (Dependent)
        % The connection to the RPC server, a dwarflink.RemoteCaller, for example to change its Timeout.
        Caller
    end

    properties (Access = private)
        OwnCaller
    end

    methods
        function obj = FunctionGroup(caller)
            % Connects the functions to an RPC server.
            obj.OwnCaller = caller;
        end

        function value = get.Caller(obj)
            value = obj.OwnCaller;
        end

        function set.Caller(obj, value)
            % MATLAB can assign the caller to itself at the end of fw.Functions.Caller.Timeout = 2.
            obj.OwnCaller = value;
        end
    end
end
