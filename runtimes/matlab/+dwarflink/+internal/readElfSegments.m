function segments = readElfSegments(content)
% Reads the loadable segments of an ELF file.
%
% content is the file as a uint8 row vector. The result is a struct array with the fields Address (at run
% time, p_vaddr), MemorySize, FileOffset and FileSize.
if numel(content) < 52 || ~isequal(content(1:4), uint8([127, 69, 76, 70])) || ~any(content(5) == [1, 2]) || ~any(content(6) == [1, 2])
    error('dwarflink:elf', 'The content is not an ELF file.');
end
is64Bit = content(5) == 2;
isLittleEndian = content(6) == 1;
if is64Bit
    size = 8;
    tableOffset = double(readUnsigned(content, isLittleEndian, 32, 8));
    entrySize = double(readUnsigned(content, isLittleEndian, 54, 2));
    count = double(readUnsigned(content, isLittleEndian, 56, 2));
else
    size = 4;
    tableOffset = double(readUnsigned(content, isLittleEndian, 28, 4));
    entrySize = double(readUnsigned(content, isLittleEndian, 42, 2));
    count = double(readUnsigned(content, isLittleEndian, 44, 2));
end

segments = struct('Address', {}, 'MemorySize', {}, 'FileOffset', {}, 'FileSize', {});
for k = 0:count - 1
    entry = tableOffset + k * entrySize;
    if readUnsigned(content, isLittleEndian, entry, 4) ~= 1
        continue
    end

    % Elf32_Phdr: p_type, p_offset, p_vaddr, p_paddr, p_filesz, p_memsz, ... with 4 bytes each.
    % Elf64_Phdr: p_type and p_flags with 4 bytes, then the same order with 8 bytes each.
    segment.Address = uint64(readUnsigned(content, isLittleEndian, entry + 2 * size, size));
    segment.MemorySize = double(readUnsigned(content, isLittleEndian, entry + 5 * size, size));
    segment.FileOffset = double(readUnsigned(content, isLittleEndian, entry + size, size));
    segment.FileSize = double(readUnsigned(content, isLittleEndian, entry + 4 * size, size));
    if segment.FileSize > segment.MemorySize || segment.FileOffset + segment.FileSize > numel(content)
        error('dwarflink:elf', 'The ELF file is damaged: a segment is outside the file or larger than in memory.');
    end
    segments(end + 1) = segment; %#ok<AGROW>
end
if isempty(segments)
    error('dwarflink:elf', 'The ELF file has no loadable segments; it must be a linked firmware, not an object file.');
end
end

function value = readUnsigned(content, isLittleEndian, offset, size)
if offset + size > numel(content)
    error('dwarflink:elf', 'The ELF file is damaged: a header is outside the file.');
end
types = {'uint8', 'uint16', '', 'uint32', '', '', '', 'uint64'};
value = dwarflink.internal.decode(content(offset + 1:offset + size), types{size}, isLittleEndian);
end
