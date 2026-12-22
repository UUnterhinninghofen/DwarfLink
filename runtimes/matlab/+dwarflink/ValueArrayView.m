classdef ValueArrayView < dwarflink.ArrayView
    % An array of numbers, Booleans, characters or enumeration values.

    properties (SetAccess = private)
        % The class of the elements, for example 'uint16'.
        ElementType
    end

    methods
        function obj = ValueArrayView(memory, address, type, dimensions)
            % Initializes the view with the class of the elements and the dimensions as in C.
            obj@dwarflink.ArrayView(memory, address, dimensions, dwarflink.internal.sizeOf(type));
            obj.ElementType = type;
        end

        function values = read(obj)
            % Reads all elements in one transfer.
            values = obj.getElements(obj.getOrder());
        end

        function write(obj, values)
            % Writes all elements in one transfer. The values have the shape of the array; for an array with
            % one dimension a row or a column.
            dwarflink.internal.checkSize(values, obj.Dimensions);
            obj.setElements(obj.getOrder(), values);
        end

        function text = readCString(obj, varargin)
            % Reads the string in a character array, up to its zero byte or the end of the array.
            %
            % text = view.readCString() expects UTF-8, view.readCString('ISO-8859-1') another encoding.
            dwarflink.internal.checkCharacters(obj.ElementType);
            text = obj.Memory.readCString(obj.Address, obj.Size, varargin{:});
        end

        function view = withLength(obj, length)
            % Returns a view of the same array with another length, for a flexible array whose length the
            % firmware stores elsewhere.
            view = dwarflink.ValueArrayView(obj.Memory, obj.Address, obj.ElementType, length);
        end
    end

    methods (Access = protected)
        function name = getElementName(obj)
            name = obj.ElementType;
        end

        function values = getElements(obj, offsets)
            % Reads the range that contains the elements in one transfer.
            if isempty(offsets)
                values = cast(zeros(size(offsets)), obj.ElementType);
                if strcmp(obj.ElementType, 'logical')
                    values = false(size(offsets));
                end
                return
            end
            first = min(offsets(:));
            range = obj.Memory.readArray(obj.getElementAddress(first), obj.ElementType, max(offsets(:)) - first + 1);
            values = reshape(range(offsets - first + 1), size(offsets));
        end

        function setElements(obj, offsets, values)
            % Writes only the given elements: one transfer for each group of neighbours in memory.
            if numel(values) == 1
                values = repmat(values, size(offsets));
            elseif numel(values) ~= numel(offsets)
                error('dwarflink:size', 'There are %d values for %d elements.', numel(values), numel(offsets));
            end
            values = dwarflink.internal.convert(values, obj.ElementType);
            obj.Memory.checkWritable(obj.Address);
            [offsets, order] = unique(offsets(:), 'last');
            values = values(order);
            ends = [find(diff(offsets) > 1); numel(offsets)];
            first = 1;
            for last = reshape(ends(ends > 0), 1, [])
                obj.Memory.writeArray(obj.getElementAddress(offsets(first)), obj.ElementType, values(first:last));
                first = last + 1;
            end
        end
    end
end
