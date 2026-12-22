function checkCharacters(type)
% Checks that data of a type can be the characters of a string.
if dwarflink.internal.sizeOf(type) ~= 1
    error('dwarflink:type', 'Data of the type ''%s'' is not a string of one-byte characters.', type);
end
end
