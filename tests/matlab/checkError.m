function checkError(identifier, action)
% Throws an error if an action does not fail with an identifier.
try
    action();
catch exception
    if ~strcmp(exception.identifier, identifier)
        rethrow(exception);
    end
    return
end
error('check:error', 'Expected the error %s.', identifier);
end
