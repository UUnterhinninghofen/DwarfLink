classdef At
    % An address as the argument for a pointer parameter of a function of the firmware:
    %
    %   fw.Functions.setLimit(dwarflink.At(0x20000010))

    properties (SetAccess = private)
        % The address, a uint64.
        Address
    end

    methods
        function obj = At(address)
            % Initializes the argument.
            obj.Address = uint64(address);
        end
    end
end
