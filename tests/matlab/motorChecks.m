function motorChecks(elf)
% Uses the code generated from testfirmware/Application.
access = RecordingAccess(dwarflink.MemoryImage.fromElf(elf));
fw = mcu.Firmware(access);

% Initial values.
checkEqual(fw.Motor.Speed, single(1.5));
checkEqual(access.take(), sprintf('R %s 4', dec2hex(fw.Motor.Address)));
checkEqual(fw.Motor.PolePairs, int16(4));
checkEqual(fw.Motor.Mode, mcu.Mode.ModeRun);
checkEqual(mcu.Mode.nameOf(fw.Motor.Mode), 'MODE_RUN');
checkEqual(mcu.Mode.nameOf(17), '17');
checkEqual(fw.Motor.Pid.Ki, single(0.1));
checkEqual(fw.Motor.Name.readCString(), 'motor0');
checkEqual(fw.Big, int64(-5));
checkEqual(fw.Ratio, 0.25);
checkEqual(fw.Ready, true);
checkEqual(char(fw.Letter), 'x');
checkEqual(fw.Led, mcu.Led.LedBlue);
checkEqual(fw.Table(:), uint8([1; 2; 3; 4]));
checkEqual(fw.Main.StaticCounter, uint16(7));
checkEqual(fw.Main.MainFunction.LocalStatic, uint32(3));
checkEqual(fw.PidPtr.Target.Kp, single(1));
checkEqual(fw.PidPtr.TargetAddress, fw.Motor.Pid.Address);

% Members, bit fields, arrays and pointers.
fw.Motor.Pid.Kp = 1.2;
fw.Motor.Flags.Prescaler = 5;
fw.Motor.Flags.Trim = -3;
fw.Motor.Matrix(2, 3) = -7;
fw.Grid(2, 3) = 0.5;
fw.Motors(2).Speed = 2;
fw.Motors(2).Pid.Kd = 3;
fw.Motors(2).Samples(end) = 8;
fw.Led = mcu.Led.LedGreen;
fw.Main.StaticCounter = 0;
fw.Main.MainFunction.LocalStatic = 4;
fw.MotorRef.TargetAddress = fw.Motors.Address;
fw.PidPtr.Target.Ki = 0.7;
access.take();
fw.Motor.Samples(4) = 100;
checkEqual(access.take(), sprintf('W %s 2', dec2hex(fw.Motor.Samples.Address + 6)));
checkEqual(fw.PidPtr.Target.Kp, single(1.2));
checkEqual(fw.Motor.Pid.Ki, single(0.7));
checkEqual(fw.Motor.Flags.Prescaler, uint32(5));
checkEqual(fw.Motor.Flags.Trim, int32(-3));
checkEqual(fw.Motor.Samples(:), uint16([0 0 0 100 0 0 0 0]).');
checkEqual(fw.Grid(:, 3), single([0; 0.5; 0]));
checkEqual(size(fw.Grid.read()), [3, 4]);
checkEqual(fw.MotorRef.at(1).Speed, single(2));
checkEqual({fw.Motors(2).Pid.Kd, fw.Motors(end).Samples(8)}, {single(3), uint16(8)});
checkEqual(fw.Led, uint32(2));
checkEqual({fw.Main.StaticCounter, fw.Main.MainFunction.LocalStatic}, {uint16(0), uint32(4)});
checkError('dwarflink:readOnly', @() writeFirst(fw.Table));
checkError('dwarflink:valueRange', @() setPrescaler(fw, 64));
checkError('dwarflink:value', @() setMain(fw, 1));
checkRejected(@() setPolePairs(fw));

% Snapshots are structs of MATLAB.
access.take();
motor = fw.Motor.read();
checkEqual(access.take(), sprintf('R %s %d', dec2hex(fw.Motor.Address), fw.Motor.Size));
checkEqual(motor.Speed, single(1.5));
checkEqual(motor.PolePairs, int16(4));
checkEqual(motor.Matrix, int8([0 0 0; 0 0 -7]));
checkEqual(motor.Flags.Trim, int32(-3));
motor.Pid.Kd = 9;
motor.Raw.F = 1;
fw.Motors(1).write(motor);
checkEqual(fw.Motors(1).Pid.Kd, single(9));
checkEqual(fw.Motors(1).PolePairs, int16(4));
checkEqual(fw.Motors(1).Raw.Word, uint32(1065353216));
checkEqual(fw.Motors(1).Raw.F, single(1));
fw.Motors.write([mcu.MotorValue(), motor]);
checkEqual(fw.Motors(1).PolePairs, int16(0));
all = fw.Motors.read();
checkEqual([all.Speed], single([0, 1.5]));

% Whole structs and arrays can be assigned, also from other data of the firmware.
fw.Motors(1) = fw.Motor;
checkEqual(isequaln(fw.Motors(1).read(), fw.Motor.read()), true);
fw.SpeedPid = struct('Kp', 1, 'Ki', 2, 'Kd', 3, 'Integral', 4);
checkEqual(fw.SpeedPid.Integral, single(4));
fw.Motor.Samples = 1:8;
checkEqual(fw.Motor.Samples(2:3), uint16([2; 3]));
fw.Motors(2).Pid = fw.SpeedPid;
checkEqual(fw.Motors(2).Pid.Kd, single(3));
checkError('dwarflink:value', @() setPid(fw, fw.Motor));

% Unions: only the changed member is written.
raw = mcu.RawValue();
raw.F = 2;
fw.RawValue.write(raw);
checkEqual(fw.RawValue.Word, uint32(1073741824));
raw = fw.RawValue.read();
checkEqual(raw.Bytes, uint8([0; 0; 0; 64]));
raw.Word = 5;
fw.RawValue = raw;
checkEqual(fw.RawValue.Bytes(1), uint8(5));
raw.F = 3;
checkError('dwarflink:overlap', @() fw.RawValue.write(raw));

% Symbols.
symbols = mcu.FirmwareSymbols();
speed = symbols.find('main.motor.speed');
checkEqual(speed.Address, fw.Motor.Address);
checkEqual({speed.Size, speed.TypeName, speed.BitSize}, {4, 'volatile float', 0});
checkEqual(symbols.find('main.motor.flags.prescaler').BitSize, 6);
checkEqual(numel(unique(symbols.Paths)), numel(symbols.Paths));
end

function writeFirst(view)
view(1) = 1; %#ok<NASGU>
end

function setPrescaler(fw, value)
fw.Motor.Flags.Prescaler = value;
end

function setMain(fw, value)
fw.Main = value;
end

function setPid(fw, value)
fw.SpeedPid = value;
end

function setPolePairs(fw)
fw.Motor.PolePairs = 1;
end

function checkRejected(action)
% The identifier of this error of MATLAB is not that of Octave.
try
    action();
catch
    return
end
error('check:error', 'A const member has been written.');
end
