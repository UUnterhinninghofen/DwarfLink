classdef StructView < dwarflink.MemoryView
    % Base class of the generated views of structs and unions, whose properties are the members.

    methods
        function obj = StructView(memory, address, size)
            % Initializes the view.
            obj@dwarflink.MemoryView(memory, address, size);
        end

        function value = read(obj)
            % Reads all members in one transfer into a struct of MATLAB.
            value = obj.readMembers(obj.Memory.readBlock(obj.Address, obj.Size));
        end

        function write(obj, value)
            % Writes all members in one transfer from a struct like the one that read returns.
            %
            % This writes the whole struct: also members that the firmware has changed since the value was
            % read, const members, and padding, which becomes 0.
            if ~isstruct(value) || numel(value) ~= 1
                error('dwarflink:value', 'The value for %s must be one struct with a field for every member.', class(obj));
            end
            obj.Memory.checkWritable(obj.Address);
            block = obj.Memory.createBlock(obj.Address, zeros(1, obj.Size, 'uint8'));
            obj.writeMembers(block, value);
            obj.Memory.writeBytes(obj.Address, block.readBytes(obj.Address, obj.Size));
        end
    end

    methods (Access = protected)
        function value = readMembers(obj, block) %#ok<STOUT,INUSD>
            % Reads all members from a copy of the struct, which needs no transfers. Generated.
            error('dwarflink:abstract', '%s has no method readMembers.', class(obj));
        end

        function writeMember(obj, block, name, value) %#ok<INUSD>
            % Writes one field of value; generated for unions and structs with an unnamed union.
            error('dwarflink:abstract', '%s has no method writeMember.', class(obj));
        end

        function writeMembers(obj, block, value)
            % Writes all members into a copy of the struct. Generated for structs whose members have their own memory.
            %
            % This is for unions, and for structs with an unnamed union: their members share memory, so it
            % matters which of them have been changed. They are found by a comparison with the bytes in the
            % field RawBytes, which come from read.
            if ~isempty(value.RawBytes)
                block.writeBytes(obj.Address, value.RawBytes);
            end
            original = obj.readMembers(block);
            names = setdiff(fieldnames(original), {'RawBytes'}, 'stable');
            changed = names(~cellfun(@(name) isequaln(original.(name), value.(name)), names));
            written = cell(size(changed));
            for k = 1:numel(changed)
                obj.writeMember(block, changed{k}, value);
                current = obj.readMembers(block);
                written{k} = current.(changed{k});
            end
            for k = 1:numel(changed) - 1
                if ~isequaln(current.(changed{k}), written{k})
                    error('dwarflink:overlap', 'The members ''%s'' and ''%s'' of %s share memory, and both have been changed.', ...
                        changed{k}, strjoin(changed(k + 1:end).', ''', '''), class(obj));
                end
            end
        end
    end
end
