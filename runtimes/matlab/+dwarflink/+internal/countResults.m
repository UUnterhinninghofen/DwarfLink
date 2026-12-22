function count = countResults(s)
% The number of results of an expression that is described by the argument of subsref: 0 for a call of a method
% that returns nothing, for example fw.Motors(2).write(value), else 1.
last = s(end);
if strcmp(last.type, '()') && numel(s) > 1
    last = s(end - 1);
end
count = double(~(strcmp(last.type, '.') && any(strcmp(last.subs, {'write', 'writeRaw', 'assign', 'delete'}))));
end
