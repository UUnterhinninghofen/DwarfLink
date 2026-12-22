function size = sizeOf(type)
% The size of a value in the memory of the target in bytes. type is a numeric class of MATLAB or 'logical'.
switch type
    case {'uint8', 'int8', 'logical'}
        size = 1;
    case {'uint16', 'int16'}
        size = 2;
    case {'uint32', 'int32', 'single'}
        size = 4;
    case {'uint64', 'int64', 'double'}
        size = 8;
    otherwise
        error('dwarflink:type', 'Values of the type ''%s'' cannot be read or written.', type);
end
end
