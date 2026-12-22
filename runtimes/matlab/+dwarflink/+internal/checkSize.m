function checkSize(values, dimensions)
% Checks that values have the shape of an array; for one with one dimension a row or a column.
isColumn = numel(dimensions) == 2 && dimensions(2) == 1;
if ~(isequal(size(values), dimensions) || (isColumn && isequal(size(values), fliplr(dimensions))))
    error('dwarflink:size', 'The values have the size %s instead of %s.', mat2str(size(values)), mat2str(dimensions));
end
end
