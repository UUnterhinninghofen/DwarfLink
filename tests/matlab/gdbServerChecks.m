function gdbServerChecks(port, processId)
% Uses the code generated from testfirmware/Application with the running program, through gdbserver.
link = dwarflink.GdbServerAccess('127.0.0.1', port);
fw = mcu.Firmware(link);

% The program runs, also after a write and when a second object connects.
checkTicks(fw);
checkEqual(fw.Motor.Speed, single(1.5));
checkEqual(fw.Motor.Name.readCString(), 'motor0');
checkEqual(fw.Table(:), uint8([1; 2; 3; 4]));
checkEqual(fw.Main.StaticCounter, uint16(8));
checkEqual(fw.PidPtr.TargetAddress, fw.Motor.Pid.Address);
fw.Motor.Flags.Prescaler = 5;
fw.Motor.Flags.Trim = -3;
checkEqual(fw.Motor.Flags.Prescaler, uint32(5));
checkEqual(fw.Motor.Flags.Trim, int32(-3));
fw.Big = -2 ^ 40;
checkEqual(fw.Big, int64(-2 ^ 40));
fw.Tick = 0;
checkTicks(fw);

% Repetitions are compressed in the answers of gdbserver; all numbers of repetitions, and more than one request.
address = fw.Motors.Address;
for count = 1:fw.Motors.Size
    bytes = [repmat(uint8(170), 1, count - 1), uint8(1)];
    link.write(address, bytes);
    checkEqual(link.read(address, count), bytes);
end
checkEqual(link.read(address, 0), zeros(1, 0, 'uint8'));
checkError('dwarflink:gdb:memory', @() link.read(uint64(16), 4));
checkError('dwarflink:gdb:memory', @() link.write(uint64(16), uint8(1)));
checkTicks(fw);

% A late answer is not taken for that to the next request. Without time to wait, the answer usually comes too late.
expected = link.read(fw.Table.Address, 4);
timeout = link.Timeout;
for k = 1:20
    link.Timeout = -1;
    try
        link.read(fw.Motor.Name.Address, 4);
    catch exception
        checkEqual(exception.identifier, 'dwarflink:gdb:noAnswer');
    end
    link.Timeout = timeout;
    checkEqual(link.read(fw.Table.Address, 4), expected);
end

% Signals neither stop the program nor disturb the connection.
system(sprintf('kill -CHLD %d', processId));
checkTicks(fw);

% The program goes on without a connection.
delete(link);
pause(0.2);
link = dwarflink.GdbServerAccess('127.0.0.1', port);
fw = mcu.Firmware(link);
checkEqual(fw.Motor.Flags.Prescaler, uint32(5));
checkTicks(fw);

system(sprintf('kill -KILL %d', processId));
pause(0.2);
checkError('dwarflink:gdb:ended', @() fw.Tick);
checkError('dwarflink:gdb:ended', @() fw.Tick);
end

function checkTicks(fw)
% Checks that the program counts.
before = fw.Tick;
pause(0.01);
if fw.Tick == before
    error('check:halted', 'The program does not run.');
end
end
