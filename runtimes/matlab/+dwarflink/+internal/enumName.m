function name = enumName(value, values, names)
% The name of an enumerator, or the number as text if there is none with this value.
position = find(values == value, 1);
if isempty(position)
    name = num2str(value);
else
    name = names{position};
end
end
