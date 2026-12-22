classdef ViewArrayView < dwarflink.ArrayView
    % An array whose elements have views: structs, unions and pointers.
    %
    % fw.Motors(2) is the view of the second element, fw.Motors(2).Speed one of its members. read returns
    % the values of all elements: a struct array, or for pointers an array of addresses.

    properties (SetAccess = private, Hidden)
        % Creates the view of an element from the memory and the address of the element.
        CreateElement
    end

    methods
        function obj = ViewArrayView(memory, address, dimensions, elementSize, createElement)
            % Initializes the view with the dimensions as in C.
            obj@dwarflink.ArrayView(memory, address, dimensions, elementSize);
            obj.CreateElement = createElement;
        end

        function values = read(obj)
            % Reads all elements in one transfer.
            obj.checkValues();
            block = obj.Memory.readBlock(obj.Address, obj.Size);
            create = obj.CreateElement;
            order = obj.getOrder();
            values = cell(size(order));
            for k = 1:numel(order)
                values{k} = read(create(block, obj.getElementAddress(order(k))));
            end
            if isempty(values)
                values = [];
            elseif isstruct(values{1}) || numel(values{1}) == 1
                values = reshape([values{:}], size(order));
            end
        end

        function write(obj, values)
            % Writes all elements in one transfer. The values have the shape of the array; for an array with
            % one dimension a row or a column.
            obj.checkValues();
            dwarflink.internal.checkSize(values, obj.Dimensions);
            obj.Memory.checkWritable(obj.Address);
            block = obj.Memory.createBlock(obj.Address, zeros(1, obj.Size, 'uint8'));
            create = obj.CreateElement;
            order = obj.getOrder();
            for k = 1:numel(order)
                if iscell(values)
                    value = values{k};
                else
                    value = values(k);
                end
                write(create(block, obj.getElementAddress(order(k))), value);
            end
            obj.Memory.writeBytes(obj.Address, block.readBytes(obj.Address, obj.Size));
        end

        function view = withLength(obj, length)
            % Returns a view of the same array with another length, for a flexible array whose length the
            % firmware stores elsewhere.
            view = dwarflink.ViewArrayView(obj.Memory, obj.Address, length, obj.ElementSize, obj.CreateElement);
        end
    end

    methods (Access = protected)
        function name = getElementName(obj)
            name = func2str(obj.CreateElement);
        end

        function view = getElements(obj, offsets)
            % The view of one element, without a transfer.
            if numel(offsets) ~= 1
                error('dwarflink:index', 'Select one element, or use read() for the values of all.');
            end
            create = obj.CreateElement;
            view = create(obj.Memory, obj.getElementAddress(offsets));
        end

        function setElements(obj, offsets, value)
            % Writes one element.
            view = obj.getElements(offsets);
            assign(view, value);
        end
    end

    methods (Access = private)
        function checkValues(obj)
            % The views of structs have no read and write if the code is generated without snapshots.
            create = obj.CreateElement;
            if ~ismethod(create(obj.Memory, obj.Address), 'read')
                error('dwarflink:value', 'Structs can only be read and written as a whole if the setting ''generateSnapshots'' is true.');
            end
        end
    end
end
