function edgeCaseChecks(elf)
% Uses the code generated from the special cases, with both byte orders.
fw = mcu.Firmware(dwarflink.MemoryImage.fromElf(elf));

% Bit fields across byte borders.
bits = fw.Bits.read();
checkEqual({bits.Low, bits.Middle, bits.High, bits.After}, {uint16(5), uint16(300), int16(-3), uint8(7)});
bits.Middle = 511;
fw.Bits.write(bits);
checkEqual({fw.Bits.Low, fw.Bits.Middle, fw.Bits.High, fw.Bits.After}, {uint16(5), uint16(511), int16(-3), uint8(7)});

% The members of the unnamed union; the snapshot keeps the pointer next to it.
checkEqual(fw.Tagged.Word, uint32(16909060));
checkEqual(fw.Tagged.Label.readCString(100), 'label');
tagged = fw.Tagged.read();
tagged.Bytes = flipud(tagged.Bytes);
fw.Tagged.write(tagged);
checkEqual(fw.Tagged.Word, uint32(67305985));
checkEqual(fw.Tagged.Label.readCString(100), 'label');

% Recursive types, three dimensions, and a flexible array.
checkEqual(fw.Owner.First.Target.Address, fw.FirstNode.Address);
fw.Matrices(4, 2, 3) = 9;
values = fw.Matrices.read();
checkEqual(size(values), [4, 2, 3]);
checkEqual(values(4, 2, 3), uint8(9));
checkEqual(fw.Matrices.readRaw(), uint8([zeros(1, 23), 9]));
fw.Packet.TargetAddress = fw.Matrices.Address;
packet = fw.Packet.Target;
data = packet.Data.withLength(4);
data(4) = 258;
checkEqual(data.read(), uint16([0; 0; 0; 258]));
checkEqual(packet.read().Length, uint8(0));

% Two types of one name.
fw.LocalFirst.B = 1;
fw.LocalSecond.C = 2;
checkEqual([fw.LocalFirst.Size, fw.LocalSecond.Size], [2, 4]);
checkEqual(fw.DeclaredFirst.read(), uint32((1:5).'));
checkEqual(fw.Handler.TargetAddress, uint64(0));
checkEqual(mcu.Wide.WideNegative, int32(-300));
end
