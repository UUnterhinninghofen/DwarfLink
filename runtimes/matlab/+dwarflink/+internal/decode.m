function values = decode(bytes, type, isLittleEndian)
% Converts bytes of the target to values, as a row vector of the class type.
if strcmp(type, 'logical')
    values = bytes ~= 0; % as in C
    return
end
if isLittleEndian ~= dwarflink.internal.isHostLittleEndian()
    bytes = reshape(flipud(reshape(bytes, dwarflink.internal.sizeOf(type), [])), 1, []);
end
values = typecast(bytes, type);
end
