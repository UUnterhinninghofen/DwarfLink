function functionChecks(access, add)
% Calls the functions of testfirmware/Functions/functions.c in a running firmware. add is the address of the function add.
fw = mcu.Firmware(access);
fw.Functions.Caller.Timeout = 20;
functions = fw.Functions;
checkEqual(functions.Caller.Timeout, 20);

% Numbers, enums and Booleans, in registers and on the stack.
checkEqual(functions.add(2, -5), int32(-3));
functions.count();
fw.Functions.count();
checkEqual(fw.Calls, int32(2));
checkEqual(functions.negate(-7), int8(7));
checkEqual(functions.isRunning(mcu.Mode.ModeRun), true);
checkEqual(functions.isRunning(mcu.Mode.ModeStop), false);
checkEqual(functions.fail(), mcu.Mode.ModeFault);
checkEqual(functions.mix(200, -2 ^ 40, 3, 1e6, 65535, 2 ^ 41), int64(200 + 2 ^ 40 + 3 + 1000000 + 65535));
checkEqual(functions.firstOfTwo(6), int32(45));
checkEqual(functions.secondOfTwo(6), int32(45));
checkEqual(functions.apply(add, 2, 3), int32(5));

% Structs and unions by value.
scaled = functions.scale(fw.Pid.read(), 0.5);
checkEqual([scaled.Kp, scaled.Ki, scaled.Kd], single([0.5, 0.25, 0]));
mirrored = functions.mirror(struct('X', 1, 'Y', 2));
checkEqual([mirrored.X, mirrored.Y], [2, 1]);
word = mcu.WordValue();
word.Word = 287454020;
checkEqual(functions.swap(word).Word, uint32(1143091985));
block = mcu.BlockValue();
block.Bytes([1, 12]) = [100, 50];
checkEqual(functions.spread(0.5, struct('X', 1, 'Y', 2), 0.25, 10, 20, block, 200), 383.75);

% Pointers: a text, arrays, a single struct, and data of the firmware.
record = functions.makeRecord(42, 2.5, 'motor');
checkEqual({record.Id, record.Value}, {int32(42), 2.5});
checkEqual(record.Name, [uint8('motor'), zeros(1, 3, 'uint8')].');
checkEqual(functions.sum([1, 2, 65535], 3), uint32(65538));
checkEqual(functions.sort([5; -1; 3], 3), int32([-1; 3; 5]));
functions.setPid(struct('Kp', 7, 'Ki', 0, 'Kd', 0));
checkEqual(fw.Pid.Kp, single(7));
functions.setPid(fw.Pid);
[address, pid] = functions.kpOf(fw.Pid);
checkEqual(address, fw.Pid.Address);
checkEqual(pid.Address == fw.Pid.Address, true);
checkEqual(functions.kpOf(dwarflink.At(fw.Pid.Address)), fw.Pid.Address);
checkEqual(functions.kpOf([]), uint64(0));
[~, changed] = functions.kpOf(struct('Kp', {1, 2}, 'Ki', 0, 'Kd', 0));
checkEqual([changed.Kp], single([1, 2]));
checkError('dwarflink:type', @() functions.sum('text', 4));

% Last, because it never returns.
functions.Caller.Timeout = 0.2;
checkError('dwarflink:rpc:notReturned', @() functions.hang());
checkError('dwarflink:rpc:busy', @() functions.add(1, 1));
end
