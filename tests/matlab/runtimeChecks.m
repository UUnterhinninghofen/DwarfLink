function runtimeChecks()
% Checks the runtime without generated code.
memoryImage();
for isLittleEndian = [true, false]
    values(isLittleEndian);
    bitFields(isLittleEndian);
    addresses(isLittleEndian);
    arrays(isLittleEndian);
end
strings();
constData();
pointers();
conversions();
symbols();
functionAccess();
rpcErrors();
end

function [memory, image] = createMemory(isLittleEndian, addressSize)
image = dwarflink.MemoryImage();
image.map(4096, 1024);
memory = dwarflink.TargetMemory(image, isLittleEndian, addressSize);
end

function memoryImage()
image = dwarflink.MemoryImage();
image.map(1000, 1);
checkEqual(image.read(768, 256), zeros(1, 256, 'uint8'));
checkError('dwarflink:unmapped', @() image.read(1023, 2));
checkError('dwarflink:unmapped', @() image.write(767, uint8(1)));
checkError('dwarflink:unmapped', @() image.read(uint64(0), 1));

% Ranges are joined and keep their content.
image.write(1000, uint8([1 2 3]));
image.map(1536, 10);
image.map(1024, 512);
checkEqual(image.read(1000, 600), [uint8([1 2 3]), zeros(1, 597, 'uint8')]);
image.map(0xFFFFFFFFFFFFFF00u64 - 256, 256);
checkEqual(image.read(0xFFFFFFFFFFFFFE00u64, 1), uint8(0));
checkError('dwarflink:elf', @() dwarflink.internal.readElfSegments(zeros(1, 100, 'uint8')));
end

function values(isLittleEndian)
memory = createMemory(isLittleEndian, 4);
memory.write(4096, 'uint32', 305419896);
expected = uint8([18 52 86 120]);
if isLittleEndian
    expected = fliplr(expected);
end
checkEqual(memory.readBytes(4096, 4), expected);
samples = {int8(-3), uint8(200), int16(-300), uint16(65535), int32(-70000), uint32(4294967295), ...
    intmin('int64'), intmax('uint64'), single(-1.5), pi, single(NaN), -Inf, true, false};
for k = 1:numel(samples)
    memory.write(4096, class(samples{k}), samples{k});
    checkEqual(memory.read(4096, class(samples{k})), samples{k});
end

% Any byte other than 0 is true in C.
memory.writeBytes(4096, uint8(5));
checkEqual(memory.read(4096, 'logical'), true);
checkEqual(memory.readBytes(4096, 0), zeros(1, 0, 'uint8'));
end

function bitFields(isLittleEndian)
memory = createMemory(isLittleEndian, 4);
memory.writeBytes(4096, uint8([255 255 255 255]));
memory.writeBitField(4096, 'uint16', 2, 3, 9, 300);
checkEqual(memory.readBitField(4096, 'uint16', 2, 3, 9), uint16(300));
memory.writeBitField(4096, 'int32', 4, 20, 5, -3);
checkEqual(memory.readBitField(4096, 'int32', 4, 20, 5), int32(-3));
memory.writeBitField(4096, 'uint16', 2, 3, 9, 511);
memory.writeBitField(4096, 'int32', 4, 20, 5, -1);
checkEqual(memory.readBytes(4096, 4), uint8([255 255 255 255]));
checkError('dwarflink:valueRange', @() memory.writeBitField(4096, 'uint16', 2, 3, 9, 512));
checkError('dwarflink:valueRange', @() memory.writeBitField(4096, 'int32', 4, 20, 5, 16));
checkError('dwarflink:valueRange', @() memory.writeBitField(4096, 'int32', 4, 20, 5, -17));
memory.writeBitField(4096, 'logical', 1, 7, 1, false);
checkEqual(memory.read(4096, 'uint8'), uint8(127));

% A field of 64 bits in 9 bytes.
memory.writeBitField(4096, 'uint64', 9, 5, 64, intmax('uint64') - 1);
checkEqual(memory.readBitField(4096, 'uint64', 9, 5, 64), intmax('uint64') - 1);
end

function addresses(isLittleEndian)
for size = [2, 4, 8]
    memory = createMemory(isLittleEndian, size);
    memory.writeAddress(4096, 4660);
    checkEqual(memory.readAddress(4096), uint64(4660));
    checkEqual(memory.readBytes(4096 + size, 1), uint8(0));
end
memory = createMemory(isLittleEndian, 4);
checkError('dwarflink:valueRange', @() memory.writeAddress(4096, 2 ^ 32));
checkError('dwarflink:valueRange', @() memory.writeAddress(4096, -1));
end

function arrays(isLittleEndian)
[~, image] = createMemory(isLittleEndian, 4);
access = RecordingAccess(image);
memory = dwarflink.TargetMemory(access, isLittleEndian, 4);
view = dwarflink.ValueArrayView(memory, 4096, 'int16', 8);
checkEqual([size(view), numel(view), length(view), isempty(view)], [8, 1, 8, 8, 0]);
write(view, 1:8);
checkEqual(access.take(), 'W 1000 16');
checkEqual(view(:), int16(1:8).');
checkEqual(access.take(), 'R 1000 16');
checkEqual(view(end), int16(8));
checkEqual(access.take(), 'R 100E 2');
checkEqual(view([2, 4]), int16([2; 4]));
checkEqual(access.take(), 'R 1002 6');
checkEqual(view.read(), int16(1:8).');
checkEqual(view.Address, uint64(4096));

% A write touches only the selected elements, with one transfer for neighbours.
access.take();
view([1, 2, 7]) = [-1, -2, -7];
checkEqual(access.take(), 'W 1000 4, W 100C 2');
checkEqual(read(view), int16([-1 -2 3 4 5 6 -7 8]).');
view(logical([0 0 1 1 0 0 0 0])) = 9;
checkEqual(view(3:4), int16([9; 9]));
view(:) = 0;
checkEqual(any(view.read()), false);
checkError('dwarflink:index', @() view(9));
checkError('dwarflink:index', @() view(0));
checkError('dwarflink:size', @() write(view, 1:7));
checkError('dwarflink:size', @() assignElements(view, 1:3, [1 2]));
checkError('dwarflink:valueRange', @() assignElements(view, 1, 40000));

% C stores rows, MATLAB columns.
matrix = dwarflink.ValueArrayView(memory, 4096, 'uint8', [2, 3]);
matrix.writeRaw(uint8(1:6));
checkEqual(matrix.read(), uint8([1 2 3; 4 5 6]));
checkEqual(matrix(2, 1), uint8(4));
checkEqual(matrix(end, :), uint8([4 5 6]));
checkEqual(matrix(1:end, end), uint8([3; 6]));
matrix(2, 2:3) = [50, 60];
checkEqual(matrix.readRaw(), uint8([1 2 3 4 50 60]));
matrix.write(uint8([1 2 3; 4 5 6]));
checkEqual(matrix.readRaw(), uint8(1:6));
cube = dwarflink.ValueArrayView(memory, 4096, 'uint8', [2, 2, 2]);
cube.writeRaw(uint8(0:7));
checkEqual(cube(2, 1, 2), uint8(5));
values = cube.read();
checkEqual(values(1, 2, 1), uint8(2));

% A flexible array.
flexible = dwarflink.ValueArrayView(memory, 4096, 'uint8', 0);
checkEqual([flexible.Size, isempty(flexible)], [0, 1]);
longer = flexible.withLength(3);
checkEqual(longer.read(), uint8([0; 1; 2]));
end

function assignElements(view, index, values)
view(index) = values; %#ok<NASGU>
end

function strings()
image = dwarflink.MemoryImage();
image.map(4096, 256);
access = RecordingAccess(image);
memory = dwarflink.TargetMemory(access, true, 4);
text = repmat('x', 1, 40);
image.write(4100, [uint8(text), uint8(0)]);
checkEqual(memory.readCString(4100, 1000), text);
checkEqual(access.take(), 'R 1004 28, R 1020 32');
checkEqual(memory.readCString(4100, 3), 'xxx');
checkEqual(memory.readCString(4100 + 40, 10), '');
image.write(4096 + 250, uint8('abcdef'));
checkEqual(memory.readCString(4096 + 250, 6), 'abcdef');
view = dwarflink.ValueArrayView(memory, 4096, 'uint16', 4);
checkError('dwarflink:type', @() view.readCString());
end

function constData()
memory = createMemory(true, 4);
view = dwarflink.ValueArrayView(memory.asReadOnly(), 4096, 'uint8', 4);
checkError('dwarflink:readOnly', @() assignElements(view, 1, 1));
checkError('dwarflink:readOnly', @() view.write([1 2 3 4]));
checkError('dwarflink:readOnly', @() memory.asReadOnly().writeAddress(4096, 1));
checkEqual([memory.asReadOnly().IsReadOnly, memory.asReadOnly().asWritable().IsReadOnly], [true, false]);
writable = dwarflink.TargetMemory(memory.Access, true, 4, true);
checkEqual(writable.asReadOnly().IsReadOnly, false);
end

function pointers()
memory = createMemory(true, 4);
pointer = dwarflink.ValuePointerView(memory, 4096, 'int32', false);
checkError('dwarflink:nullPointer', @() pointer.at(0));
pointer.TargetAddress = 4200;
pointer.Target = -5;
checkEqual(memory.read(4200, 'int32'), int32(-5));
target = pointer.asArray(3);
target(3) = 7;
checkEqual(pointer.at(2), int32(7));
pointer.TargetAddress = 4208;
checkEqual(pointer.at(-2), int32(-5));
pointer.TargetAddress = 4294967295;
checkError('dwarflink:outOfRange', @() pointer.at(1));

% The target of a const pointer can be written, unless it is const itself.
constant = dwarflink.ValuePointerView(memory.asReadOnly(), 4096, 'int32', false);
pointer.TargetAddress = 4200;
constant.Target = 1;
checkEqual(pointer.Target, int32(1));
checkError('dwarflink:readOnly', @() constant.write(0));
toConst = dwarflink.ValuePointerView(memory, 4096, 'int32', true);
toConst = toConst.asArray(1);
checkError('dwarflink:readOnly', @() assignElements(toConst, 1, 1));
end

function conversions()
convert = @dwarflink.internal.convert;
checkEqual(convert(3.6, 'int8'), int8(4));
checkEqual(convert('A', 'uint8'), uint8(65));
checkEqual(convert(true, 'single'), single(1));
checkEqual(convert(uint64(5), 'int64'), int64(5));
checkEqual(convert(2, 'logical'), true);
checkError('dwarflink:valueRange', @() convert(256, 'uint8'));
checkError('dwarflink:valueRange', @() convert(-1, 'uint8'));
checkError('dwarflink:valueRange', @() convert(NaN, 'int32'));
checkError('dwarflink:valueRange', @() convert(intmax('uint64'), 'int64'));
checkError('dwarflink:value', @() convert({1}, 'uint8'));
checkError('dwarflink:value', @() convert(1 + 2i, 'double'));
end

function symbols()
table = dwarflink.SymbolTable({'main.a', 0x20000000u64, 4, 'float', 0, 0; 'main.b', 0x20000004u64, 1, 'int', 3, 2});
checkEqual(table.Paths, {'main.a'; 'main.b'});
symbol = table.find('main.b');
checkEqual(symbol.Address, 0x20000004u64);
checkEqual([symbol.Size, symbol.LeastSignificantBit, symbol.BitSize], [1, 3, 2]);
checkEqual([table.contains('main.a'), table.contains('main.A')], [true, false]);
checkError('dwarflink:symbol', @() table.find('main.c'));
end

function functionAccess()
image = dwarflink.MemoryImage();
image.map(4096, 16);
access = dwarflink.FunctionAccess(@(address, count) image.read(address, count).', @(address, bytes) image.write(address, bytes));
memory = dwarflink.TargetMemory(access, true, 4);
memory.write(4096, 'double', 2.5);
checkEqual(memory.read(4096, 'double'), 2.5);
wrong = dwarflink.TargetMemory(dwarflink.FunctionAccess(@(address, count) zeros(1, count), []), true, 4);
checkError('dwarflink:transport', @() wrong.read(4096, 'double'));
end

function rpcErrors()
memory = createMemory(true, 4);
caller = dwarflink.RemoteCaller(memory, 4096, 16);
caller.Timeout = 0.02;
checkError('dwarflink:rpc:noServer', @() caller.prepare('f', 1, 0, 0));
memory.write(4096, 'uint32', 1347570756);
memory.write(4100, 'uint16', 64);
memory.write(4102, 'uint8', 2);
checkError('dwarflink:rpc:noServer', @() caller.prepare('f', 1, 0, 0));
memory.write(4102, 'uint8', 1);
call = caller.prepare('f', 1, 0, 0);
checkError('dwarflink:rpc:notStarted', @() call.execute());
checkError('dwarflink:rpc:busy', @() call.execute());
checkError('dwarflink:rpc:tooMuchData', @() call.passPointer(0, zeros(1, 65), 'uint8', false));
checkError('dwarflink:value', @() call.passAddress(0, dwarflink.PointerView(memory, 4096)));
end
