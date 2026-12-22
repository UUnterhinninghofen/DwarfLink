function checkEqual(actual, expected)
% Throws an error if two values differ in class, size or content.
if ~strcmp(class(actual), class(expected)) || ~isequaln(actual, expected)
    error('check:equal', 'Expected %s, got %s.', describe(expected), describe(actual));
end
end

function text = describe(value)
if isnumeric(value) || islogical(value) || ischar(value)
    text = [class(value), ' ', mat2str(value)];
else
    text = ['a ', class(value)];
end
end
