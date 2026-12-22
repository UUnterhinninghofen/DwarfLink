function packageChecks(folder, elf, package)
% Uses everything in a generated package: loads each file, and reads and writes all data of the firmware.
%
% folder contains the folder of the package, whose files are read to find out what they are.
zeroValues = containers.Map();
useFiles(fullfile(folder, ['+', package]), package, zeroValues);

fw = feval([package, '.Firmware'], dwarflink.MemoryImage.fromElf(elf));
symbols = feval([package, '.FirmwareSymbols']);
checkEqual(isa(symbols, 'dwarflink.SymbolTable'), true);
useGroup(fw, zeroValues);
end

function useFiles(folder, package, zeroValues)
files = dir(fullfile(folder, '*.m'));
if isempty(files)
    error('check:package', 'The package %s is empty.', package);
end
packages = dir(fullfile(folder, '+*'));
for k = 1:numel(packages)
    useFiles(fullfile(folder, packages(k).name), [package, '.', packages(k).name(2:end)], zeroValues);
end
for k = 1:numel(files)
    [~, name] = fileparts(files(k).name);
    text = fileread(fullfile(folder, files(k).name));
    fullName = [package, '.', name];
    kind = regexp(text, '^(classdef|function [\w]+ =) (\w+)', 'tokens', 'once');
    checkEqual(kind{2}, name);
    if ~isempty(strfind(text, 'properties (Constant)')) %#ok<STREMP>
        enumeration = feval(fullName);
        items = properties(enumeration);
        for n = 1:numel(items)
            nameOf = str2func([fullName, '.nameOf']);
            checkEqual(ischar(nameOf(enumeration.(items{n}))), true);
        end
    elseif strncmp(text, 'function value', 14)
        view = regexp(text, 'read\(\) of ([\w.]+),', 'tokens', 'once');
        zeroValues(view{1}) = feval(fullName);
    end
end
end

function useGroup(group, zeroValues)
names = properties(group);
for k = 1:numel(names)
    value = group.(names{k});
    if isa(value, 'dwarflink.VariableGroup')
        useGroup(value, zeroValues);
    elseif isa(value, 'dwarflink.MemoryView')
        useView(value, zeroValues, 0);
        group.(names{k}) = value; % does nothing
    elseif ~isa(value, 'dwarflink.FunctionGroup')
        checkEqual(isnumeric(value) || islogical(value), true);
    end
end
end

function useView(view, zeroValues, depth)
if depth > 6
    return % a recursive type
end
if isa(view, 'dwarflink.ViewArrayView') && numel(view) > 0 && ~ismethod(view(1), 'read')
    checkError('dwarflink:value', @() read(view)); % without snapshots
elseif ismethod(view, 'read')
    value = read(view);
    if view.Memory.IsReadOnly
        checkError('dwarflink:readOnly', @() write(view, value));
    else
        write(view, value);
    end
    checkEqual(read(view), value);
end
if isa(view, 'dwarflink.ViewArrayView')
    for k = unique(min([1, numel(view)], numel(view)))
        if k > 0
            useView(view(k), zeroValues, depth + 1);
        end
    end
elseif isa(view, 'dwarflink.ValueArrayView')
    checkEqual(view(:), reshape(read(view), [], 1));
elseif isa(view, 'dwarflink.PointerView')
    if (isa(view, 'dwarflink.ViewPointerView') || isa(view, 'dwarflink.ValuePointerView')) && view.TargetAddress ~= 0
        try
            view.Memory.readBytes(view.TargetAddress, 1);
        catch
            return % memory that the ELF file does not have
        end
        if isa(view, 'dwarflink.ViewPointerView')
            useView(view.Target, zeroValues, depth + 1);
        else
            checkEqual(class(view.Target), view.ElementType);
        end
    end
elseif ~isa(view, 'dwarflink.OpaqueView')
    if isa(view, 'dwarflink.StructView')
        % The struct of zeros has the same fields of the same classes.
        checkSame(zeroValues(class(view)), value);
    end
    names = setdiff(properties(view), {'Address', 'Size'});
    for k = 1:numel(names)
        member = view.(names{k});
        if isa(member, 'dwarflink.MemoryView')
            useView(member, zeroValues, depth + 1);
            view.(names{k}) = member; % does nothing
        elseif isa(view, 'dwarflink.StructView')
            checkEqual(member, value.(names{k}));
        end
    end
end
end

function checkSame(first, second)
checkEqual(class(first), class(second));
if isstruct(first)
    checkEqual(fieldnames(first), fieldnames(second));
    names = fieldnames(first);
    for k = 1:numel(names)
        if numel(first) > 0
            checkSame(first(1).(names{k}), second(1).(names{k}));
        end
    end
else
    checkEqual(size(first), size(second));
end
end
