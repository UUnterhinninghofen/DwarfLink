classdef ArrayView < dwarflink.MemoryView
    % Base class of the views of arrays. An array is used like one of MATLAB, but its data is in the target:
    %
    %   fw.Motor.Samples(1)              % the first element, samples[0] in C; one transfer
    %   fw.Motor.Samples(end) = 5
    %   fw.Motor.Samples(1:3) = [1 2 3]  % one transfer
    %   all = fw.Motor.Samples(:)        % one transfer
    %   fw.Grid(2, 3)                    % grid[1][2] in C
    %
    % Indices start at 1, as always in MATLAB. read and write transfer the whole array in its shape; an array
    % with one dimension is a column.

    properties (SetAccess = private)
        % The number of elements in each dimension, as size returns it.
        Dimensions
    end

    properties (SetAccess = private, Hidden)
        % The size of an element in bytes.
        ElementSize
    end

    methods
        function obj = ArrayView(memory, address, dimensions, elementSize)
            % Initializes the view with the dimensions as in C: 8 or [3, 4].
            obj@dwarflink.MemoryView(memory, address, prod(dimensions) * elementSize);
            if numel(dimensions) == 1
                dimensions = [dimensions, 1];
            end
            obj.Dimensions = dimensions;
            obj.ElementSize = elementSize;
        end

        function varargout = size(obj, varargin)
            % The size of the array, as for an array of MATLAB.
            [varargout{1:max(nargout, 1)}] = size(obj.getOrder(), varargin{:});
        end

        function count = numel(obj, varargin)
            % The number of elements.
            count = prod(obj.Dimensions);
        end

        function count = length(obj)
            % The number of elements in the longest dimension.
            count = max(obj.Dimensions);
            if any(obj.Dimensions == 0)
                count = 0;
            end
        end

        function count = ndims(obj)
            % The number of dimensions.
            count = numel(obj.Dimensions);
        end

        function result = isempty(obj)
            % Whether the array has no elements; a flexible array has none before withLength.
            result = any(obj.Dimensions == 0);
        end

        function index = end(obj, position, count)
            % The last index in a dimension.
            if position < count
                index = obj.Dimensions(position);
            else
                index = prod(obj.Dimensions(position:end));
            end
        end

        function disp(obj)
            % Describes the array, without a transfer.
            fprintf('  %s: %s %s at 0x%s\n', class(obj), obj.getSizeText(), obj.getElementName(), dec2hex(obj.Address, 8));
        end

        function varargout = subsref(obj, s)
            % Reads elements, properties and methods.
            if strcmp(s(1).type, '()')
                value = obj.getElements(obj.select(s(1).subs));
                if numel(s) == 1
                    varargout{1} = value;
                else
                    [varargout{1:dwarflink.internal.countResults(s)}] = dwarflink.internal.readChain(value, s(2:end));
                end
            elseif strcmp(s(1).type, '.') && ~ismethod(obj, s(1).subs)
                value = builtin('subsref', obj, s(1));
                if numel(s) == 1
                    varargout{1} = value;
                else
                    [varargout{1:dwarflink.internal.countResults(s)}] = dwarflink.internal.readChain(value, s(2:end));
                end
            elseif strcmp(s(1).type, '.')
                [varargout{1:dwarflink.internal.countResults(s)}] = dwarflink.internal.readChain(obj, s);
            else
                error('dwarflink:index', 'Use parentheses to read elements of the array.');
            end
        end

        function obj = subsasgn(obj, s, value)
            % Writes elements, or members of an element.
            if ~strcmp(s(1).type, '()')
                error('dwarflink:index', 'Use parentheses to write elements of the array.');
            end
            offsets = obj.select(s(1).subs);
            if numel(s) == 1
                obj.setElements(offsets, value);
            else
                dwarflink.internal.writeChain(obj.getElements(offsets), s(2:end), value);
            end
        end
    end

    methods (Hidden)
        function count = numArgumentsFromSubscript(obj, s, context) %#ok<INUSD>
            % The view is one object, although numel returns the number of elements. MATLAB calls this
            % method, Octave does not.
            count = dwarflink.internal.countResults(s);
        end
    end

    methods (Access = protected)
        function order = getOrder(obj)
            % The position in C of every element, in the shape of the array: C stores rows, MATLAB columns.
            if numel(obj.Dimensions) == 2 && obj.Dimensions(2) == 1
                order = (0:obj.Dimensions(1) - 1).';
            else
                order = permute(reshape(0:prod(obj.Dimensions) - 1, fliplr(obj.Dimensions)), numel(obj.Dimensions):-1:1);
            end
        end

        function name = getElementName(obj) %#ok<STOUT>
            % The type of the elements for disp.
            error('dwarflink:abstract', '%s has no method getElementName.', class(obj));
        end

        function values = getElements(obj, offsets) %#ok<STOUT,INUSD>
            % The elements at positions in C, in the shape of offsets.
            error('dwarflink:abstract', '%s has no method getElements.', class(obj));
        end

        function setElements(obj, offsets, values) %#ok<INUSD>
            % Writes the elements at positions in C.
            error('dwarflink:abstract', '%s has no method setElements.', class(obj));
        end

        function text = getSizeText(obj)
            % The dimensions as text, for example 3x4.
            text = regexprep(num2str(obj.Dimensions), '\s+', 'x');
        end

        function address = getElementAddress(obj, offset)
            % The address of an element; offset is its position in C.
            address = obj.Address + offset * obj.ElementSize;
        end
    end

    methods (Access = private)
        function offsets = select(obj, subscripts)
            % The positions in C of the selected elements, in the shape of the selection.
            order = obj.getOrder();
            try
                offsets = order(subscripts{:});
            catch exception
                error('dwarflink:index', 'Invalid index for an array of %s elements: %s', obj.getSizeText(), exception.message);
            end
        end
    end
end
