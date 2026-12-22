classdef MemoryImage < dwarflink.MemoryAccess
    % A target memory in the memory of the PC, for tests and for work without a target.
    %
    % Only mapped memory can be read and written, like on a target. Memory is mapped in pages of PageSize
    % bytes; bytes that nothing was written to are 0.

    properties (Constant)
        % The size of the parts in which memory is mapped, in bytes.
        PageSize = 256
    end

    properties (Access = private)
        % The address of the first byte of each block; blocks neither overlap nor touch each other.
        Starts = zeros(1, 0, 'uint64')

        % The bytes of the blocks.
        Blocks = {}
    end

    methods (Static)
        function image = fromElf(path)
            % Creates an image with the initial content of a firmware: the loadable segments of its ELF file.
            %
            % The segments are placed at the addresses the firmware uses at run time (virtual addresses).
            % Initialized variables have their initial values, although a microcontroller copies them from
            % flash to RAM only at startup.
            file = fopen(path, 'r');
            if file < 0
                error('dwarflink:elf', 'The file ''%s'' cannot be opened.', path);
            end
            content = fread(file, Inf, '*uint8').';
            fclose(file);

            image = dwarflink.MemoryImage();
            segments = dwarflink.internal.readElfSegments(content);
            for k = 1:numel(segments)
                segment = segments(k);
                image.map(segment.Address, segment.MemorySize);
                image.write(segment.Address, content(segment.FileOffset + 1:segment.FileOffset + segment.FileSize));
            end
        end
    end

    methods
        function map(obj, address, size)
            % Makes a range of addresses accessible. Pages that are mapped already keep their content.
            if size == 0
                return
            end
            address = uint64(address);
            lead = mod(address, obj.PageSize);
            start = address - lead;
            count = ceil((double(lead) + double(size)) / obj.PageSize) * obj.PageSize;

            % Joins the new range with all blocks that it overlaps or touches.
            lengths = uint64(reshape(cellfun(@numel, obj.Blocks), 1, []));
            joined = obj.Starts <= start + count & obj.Starts + lengths >= start;
            newStart = min([start, obj.Starts(joined)]);
            newEnd = max([start + count, obj.Starts(joined) + lengths(joined)]);
            bytes = zeros(1, double(newEnd - newStart), 'uint8');
            for k = find(joined)
                first = double(obj.Starts(k) - newStart);
                bytes(first + 1:first + numel(obj.Blocks{k})) = obj.Blocks{k};
            end
            obj.Starts = [obj.Starts(~joined), newStart];
            obj.Blocks = [obj.Blocks(~joined), {bytes}];
        end

        function bytes = read(obj, address, count)
            % Reads consecutive bytes. All of them must be mapped.
            [block, first] = obj.find(address, count);
            bytes = obj.Blocks{block}(first + 1:first + count);
        end

        function write(obj, address, bytes)
            % Writes consecutive bytes. All of them must be mapped, otherwise nothing is written.
            if isempty(bytes)
                return
            end
            [block, first] = obj.find(address, numel(bytes));
            obj.Blocks{block}(first + 1:first + numel(bytes)) = bytes;
        end
    end

    methods (Access = private)
        function [block, first] = find(obj, address, count)
            address = uint64(address);
            for block = 1:numel(obj.Starts)
                first = double(address - obj.Starts(block));
                if address >= obj.Starts(block) && first + count <= numel(obj.Blocks{block})
                    return
                end
            end
            error('dwarflink:unmapped', 'The memory image has no memory for the %d bytes at 0x%s.', count, dec2hex(address));
        end
    end
end
