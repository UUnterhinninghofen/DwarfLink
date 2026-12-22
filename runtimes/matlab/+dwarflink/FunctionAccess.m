classdef FunctionAccess < dwarflink.MemoryAccess
    % A transport that calls two functions, for example those of an existing proxy or library:
    %
    %   link = dwarflink.FunctionAccess( ...
    %       @(address, count) proxy.readMemory(address, count), ...
    %       @(address, bytes) proxy.writeMemory(address, bytes));

    properties (SetAccess = private)
        % bytes = ReadFunction(address, count), as dwarflink.MemoryAccess.read
        ReadFunction

        % WriteFunction(address, bytes), as dwarflink.MemoryAccess.write
        WriteFunction
    end

    methods
        function obj = FunctionAccess(readFunction, writeFunction)
            % Initializes the transport with its two functions.
            obj.ReadFunction = readFunction;
            obj.WriteFunction = writeFunction;
        end

        function bytes = read(obj, address, count)
            % Reads consecutive bytes.
            readFunction = obj.ReadFunction;
            bytes = readFunction(address, count);
        end

        function write(obj, address, bytes)
            % Writes consecutive bytes.
            writeFunction = obj.WriteFunction;
            writeFunction(address, bytes);
        end
    end
end
