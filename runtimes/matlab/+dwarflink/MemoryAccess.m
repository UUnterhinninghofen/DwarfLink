classdef MemoryAccess < handle
    % The transport to the memory of a target: a debug probe, a remote procedure call, a simulation.
    %
    % Derive a class from it, or use dwarflink.FunctionAccess with two function handles. The contract is
    % bytes only: byte order, types and bit fields are decoded by dwarflink.TargetMemory. Every call is one
    % transfer. A failed transfer is reported with error(), which reaches the caller of the generated code.

    % Abstract methods are not used, because Octave does not support their declaration.
    methods
        function bytes = read(obj, address, count) %#ok<STOUT,INUSD>
            % Reads consecutive bytes. address is a uint64, count a double; bytes is a uint8 vector with count elements.
            error('dwarflink:abstract', '%s has no method read(obj, address, count).', class(obj));
        end

        function write(obj, address, bytes) %#ok<INUSD>
            % Writes consecutive bytes. address is a uint64, bytes a uint8 row vector.
            error('dwarflink:abstract', '%s has no method write(obj, address, bytes).', class(obj));
        end
    end
end
