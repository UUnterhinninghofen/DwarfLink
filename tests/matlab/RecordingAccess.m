classdef RecordingAccess < dwarflink.MemoryAccess
    % A transport that records the transfers to another one as texts, for example 'R 20000000 4'.

    properties
        Transfers = {}
    end

    properties (Access = private)
        Access
    end

    methods
        function obj = RecordingAccess(access)
            obj.Access = access;
        end

        function bytes = read(obj, address, count)
            access = obj.Access;
            bytes = access.read(address, count);
            obj.Transfers{end + 1} = sprintf('R %s %d', dec2hex(address), count);
        end

        function write(obj, address, bytes)
            access = obj.Access;
            access.write(address, bytes);
            obj.Transfers{end + 1} = sprintf('W %s %d', dec2hex(address), numel(bytes));
        end

        function transfers = take(obj)
            % Returns the transfers since the last call.
            transfers = strjoin(obj.Transfers, ', ');
            obj.Transfers = {};
        end
    end
end
