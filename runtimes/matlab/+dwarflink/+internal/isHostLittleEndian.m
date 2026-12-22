function result = isHostLittleEndian()
% Whether this computer stores the least significant byte first.
persistent isLittleEndian
if isempty(isLittleEndian)
    isLittleEndian = typecast(uint8([1, 0]), 'uint16') == 1;
end
result = isLittleEndian;
end
