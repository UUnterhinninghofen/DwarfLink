function varargout = readChain(value, s)
% Evaluates the rest of an expression like fw.Motors(2).Pid.Kp, whose first part belongs to a class with its own subsref.
%
% Every step is evaluated on its own, so that the subsref of each object is used.
k = 1;
while k <= numel(s)
    name = s(k).subs;
    if strcmp(s(k).type, '.') && ~isstruct(value) && ismethod(value, name)
        arguments = {};
        if k < numel(s) && strcmp(s(k + 1).type, '()')
            k = k + 1;
            arguments = s(k).subs;
        end
        if k == numel(s) && dwarflink.internal.countResults(s) == 0
            feval(name, value, arguments{:});
            return
        end
        value = feval(name, value, arguments{:});
    elseif strcmp(s(k).type, '.')
        value = value.(name);
    else
        value = subsref(value, s(k));
    end
    k = k + 1;
end
varargout{1} = value;
end
