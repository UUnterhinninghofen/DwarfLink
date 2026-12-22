function result = convert(values, type)
% Converts values to the type that they have in the target.
%
% Fractions are rounded, as MATLAB does it. A value outside the range of the type is an error: it is neither
% saturated as in MATLAB nor cut off as in C.
if ischar(values)
    values = double(values);
end
if ~(isnumeric(values) || islogical(values)) || ~isreal(values)
    error('dwarflink:value', 'A value of the class ''%s'' cannot be written to data of the type ''%s''.', class(values), type);
end
if strcmp(class(values), type)
    result = values;
elseif strcmp(type, 'logical')
    result = values ~= 0;
elseif any(strcmp(type, {'single', 'double'}))
    result = cast(values, type);
else
    rounded = values;
    if ~islogical(values)
        rounded = round(values);
    end
    result = cast(rounded, type);
    if ~isequal(cast(result, class(rounded)), rounded)
        error('dwarflink:valueRange', 'The value is outside the range of the type ''%s''.', type);
    end
end
end
