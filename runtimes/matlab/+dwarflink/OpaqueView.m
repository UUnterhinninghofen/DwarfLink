classdef OpaqueView < dwarflink.MemoryView
    % Data of a type that MATLAB does not have, for example long double, as bytes.

    methods
        function obj = OpaqueView(memory, address, size)
            % Initializes the view.
            obj@dwarflink.MemoryView(memory, address, size);
        end

        function bytes = read(obj)
            % Reads the bytes in one transfer, as readRaw.
            bytes = obj.readRaw();
        end

        function write(obj, bytes)
            % Writes the bytes in one transfer, as writeRaw.
            obj.writeRaw(bytes);
        end
    end
end
