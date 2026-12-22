function value = writeChain(value, s, newValue)
% Executes the rest of an assignment like fw.Motors(2).Pid.Kp = 1, whose first part belongs to a class with its own subsasgn.
if numel(s) > 1
    inner = dwarflink.internal.readChain(value, s(1));
    newValue = dwarflink.internal.writeChain(inner, s(2:end), newValue);
    if isa(newValue, 'handle')
        return % the data has been written already
    end
end
if strcmp(s(1).type, '.')
    value.(s(1).subs) = newValue;
else
    value = subsasgn(value, s(1), newValue);
end
end
