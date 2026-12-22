function bytes = encode(values, isLittleEndian)
% Converts values to the bytes of the target, as a uint8 row vector. The class of the values is that of the target.
if islogical(values)
    bytes = uint8(reshape(values, 1, []));
    return
end
bytes = typecast(reshape(values, 1, []), 'uint8');
if isLittleEndian ~= dwarflink.internal.isHostLittleEndian()
    bytes = reshape(flipud(reshape(bytes, dwarflink.internal.sizeOf(class(values)), [])), 1, []);
end
end
