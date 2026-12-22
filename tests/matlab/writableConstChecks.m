function writableConstChecks(elf)
% Uses the code generated with writableConst.
fw = mcu.Firmware(dwarflink.MemoryImage.fromElf(elf));
fw.Motor.PolePairs = 8;
fw.Table(1) = 10;
checkEqual(fw.Motor.PolePairs, int16(8));
checkEqual(fw.Table(:), uint8([10; 2; 3; 4]));
fw.Table = [10, 20, 30, 40];
checkEqual(fw.Table(2), uint8(20));
end
