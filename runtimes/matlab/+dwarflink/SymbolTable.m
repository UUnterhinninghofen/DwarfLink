classdef SymbolTable < handle
    % The variables and members of a firmware with their addresses, for tools that work with names and
    % addresses, such as recorders:
    %
    %   symbols = mcu.FirmwareSymbols();
    %   info = symbols.find('main.motor.speed');

    properties (SetAccess = private)
        % The paths of C names in the order of the symbols, a cell array.
        Paths
    end

    properties (Access = private)
        % One row for each symbol, and the number of the row for each path.
        Rows
        Index
    end

    methods
        function obj = SymbolTable(rows)
            % Initializes the table with rows of path, address, size, C type, lowest bit and number of bits.
            obj.Rows = rows;
            obj.Paths = rows(:, 1);
            obj.Index = containers.Map('KeyType', 'char', 'ValueType', 'double');
            for k = 1:size(rows, 1)
                obj.Index(rows{k, 1}) = k;
            end
        end

        function result = contains(obj, path)
            % Whether there is a symbol with this path; upper and lower case are different.
            index = obj.Index;
            result = isKey(index, path);
        end

        function symbol = find(obj, path)
            % Finds a symbol. The result is a struct with
            %
            %   Path                  the path of C names
            %   Address               the address, for a bit field that of its storage bytes
            %   Size                  the size in bytes, for a bit field that of its storage bytes
            %   TypeName              the type as written in C
            %   LeastSignificantBit   the position of the lowest bit of a bit field, else 0
            %   BitSize               the number of bits of a bit field, else 0
            if ~obj.contains(path)
                error('dwarflink:symbol', 'The firmware has no symbol "%s".', path);
            end
            index = obj.Index;
            row = obj.Rows(index(path), :);
            symbol = struct('Path', row{1}, 'Address', row{2}, 'Size', row{3}, 'TypeName', row{4}, 'LeastSignificantBit', row{5}, 'BitSize', row{6});
        end
    end
end
