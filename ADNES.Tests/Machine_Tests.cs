using System;
using System.Collections.Generic;
using System.Linq;
using ADNES.APU.Output;
using ADNES.Cartridge;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Controller;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests
{
    /// <summary>
    ///     Unit Tests for the timing and communication between the CPU and PPU
    /// </summary>
    [TestClass]
    public class Machine_Tests
    {
        /// <summary>
        ///     Creates a Machine that's powered on with the given program at $C000
        /// </summary>
        private static Machine PowerOn(params byte[] program) =>
            new(new NESCartridge(TestRom.BuildProgram(program)).MemoryMapper, new NESController(), new NESController());

        /// <summary>
        ///     Steps the Machine and returns the number of CPU cycles that elapsed
        /// </summary>
        private static long Step(Machine machine)
        {
            var start = machine.CPUCycles;
            machine.Step();
            return machine.CPUCycles - start;
        }

        /// <summary>
        ///     Steps the Machine once for each of the given number of cycles, and verifies that's how long the step took
        ///
        ///     A step that takes an NMI includes the 7 cycles for that and the first instruction of the handler, which is
        ///     the RTI of the TestRom (13 cycles in total)
        /// </summary>
        private static void AssertSteps(Machine machine, params long[] expectedCycles)
        {
            for (var i = 0; i < expectedCycles.Length; i++)
                Assert.AreEqual(expectedCycles[i], Step(machine), $"Step {i}");
        }

        [TestMethod]
        public void Step_BranchTaken_TicksPPU3TimesPerCPUCycle()
        {
            //BCC +$00
            var machine = PowerOn(0x90, 0x00);

            Assert.AreEqual(3, Step(machine));
            Assert.AreEqual(9, machine.PPUCycles);
        }

        /// <summary>
        ///     INC reads the register once and writes it twice, but the PPU only has to catch up for the first of those
        /// </summary>
        [TestMethod]
        public void Step_INCOfPPURegister_TicksPPU3TimesPerCPUCycle()
        {
            //INC $2000
            var machine = PowerOn(0xEE, 0x00, 0x20);

            Assert.AreEqual(6, Step(machine));
            Assert.AreEqual(18, machine.PPUCycles);
        }

        [TestMethod]
        public void Step_ReturnsTrueOncePerFrame()
        {
            const int cyclesPerFrame = 341 * 262;

            //JMP $C000
            var machine = PowerOn(0x4C, 0x00, 0xC0);
            while (!machine.Step()) { }

            for (var frame = 0; frame < 3; frame++)
            {
                var start = machine.PPUCycles;
                while (!machine.Step()) { }

                //A JMP takes 9 PPU cycles, and the frame can be completed anywhere in it
                Assert.AreEqual(cyclesPerFrame, machine.PPUCycles - start, 9);
            }
        }

        [TestMethod]
        public void OAMDMA_OnEvenCycle_IdlesCPUFor513Cycles()
        {
            //LDA #$02, STA $4014, STA $0200
            var machine = PowerOn(0xA9, 0x02, 0x8D, 0x14, 0x40, 0x8D, 0x00, 0x02);
            machine.Step();
            machine.Step();

            for (var i = 0; i < 513; i++)
                Assert.AreEqual(1, Step(machine), $"Idle cycle {i}");

            Assert.AreNotEqual(1, Step(machine));
        }

        [TestMethod]
        public void OAMDMA_OnOddCycle_IdlesCPUFor514Cycles()
        {
            //LDA #$02, STA $10, STA $4014, STA $0200
            var machine = PowerOn(0xA9, 0x02, 0x85, 0x10, 0x8D, 0x14, 0x40, 0x8D, 0x00, 0x02);
            machine.Step();
            machine.Step();
            machine.Step();

            for (var i = 0; i < 514; i++)
                Assert.AreEqual(1, Step(machine), $"Idle cycle {i}");

            Assert.AreNotEqual(1, Step(machine));
        }

        /// <summary>
        ///     What counts is the cycle of the write itself, not the one that the instruction starts at
        /// </summary>
        [TestMethod]
        [DataRow(new byte[] { 0x8D, 0x14, 0x40 }, 513, DisplayName = "STA $4014 (4 cycles)")]
        [DataRow(new byte[] { 0x9D, 0x14, 0x40 }, 514, DisplayName = "STA $4014,X (5 cycles)")]
        public void OAMDMA_DependsOnCycleOfWrite(byte[] instruction, int expected)
        {
            //LDA #$02, the instruction, STA $0200
            var machine = PowerOn([0xA9, 0x02, ..instruction, 0x8D, 0x00, 0x02]);
            machine.Step();
            machine.Step();

            var idleCycles = 0;
            while (Step(machine) == 1)
                idleCycles++;

            Assert.AreEqual(expected, idleCycles);
        }

        [TestMethod]
        public void OAMDMA_DoesNotChangeTimingOfLaterInstructions()
        {
            //LDA #$02, STA $4014, STA $0200
            var machine = PowerOn(0xA9, 0x02, 0x8D, 0x14, 0x40, 0x8D, 0x00, 0x02);
            machine.Step();
            Assert.AreEqual(4, Step(machine));

            for (var i = 0; i < 513; i++)
                machine.Step();

            Assert.AreEqual(4, Step(machine));
        }

        /// <summary>
        ///     Instructions access PPU registers in their last cycle, so by then the PPU has to have caught up with the
        ///     cycles before it (3 dots each), plus the first 2 dots of the last one
        /// </summary>
        [TestMethod]
        [DataRow(new byte[] { 0xAD, 0x00, 0x20 }, 3, DisplayName = "LDA $2000")]
        [DataRow(new byte[] { 0xAD, 0xF8, 0x3F }, 3, DisplayName = "LDA $3FF8 (mirror)")]
        [DataRow(new byte[] { 0xBD, 0x00, 0x20 }, 3, DisplayName = "LDA $2000,X")]
        [DataRow(new byte[] { 0xBD, 0xFF, 0x1F }, 4, DisplayName = "LDA $1FFF,X (crosses page)")]
        public void PPURegisterRead_PPUHasCaughtUp(byte[] program, int cyclesBeforeAccess)
        {
            var ppuCyclesAtAccess = 0L;
            Machine machine = null;
            var mapper = new PPUAccessProbe(new NESCartridge(TestRom.BuildProgram([0xA2, 0x01, ..program])).MemoryMapper,
                () => ppuCyclesAtAccess = machine.PPUCycles);
            machine = new Machine(mapper, new NESController(), new NESController());
            machine.Step();
            var start = machine.PPUCycles;

            machine.Step();

            Assert.AreEqual(cyclesBeforeAccess * 3 + 2, ppuCyclesAtAccess - start);
            Assert.AreEqual((cyclesBeforeAccess + 1) * 3, machine.PPUCycles - start);
        }

        [TestMethod]
        public void PPURegisterWrite_PPUHasCaughtUp()
        {
            //STA $2002
            var ppuCyclesAtAccess = 0L;
            Machine machine = null;
            var mapper = new PPUAccessProbe(new NESCartridge(TestRom.BuildProgram(0x8D, 0x02, 0x20)).MemoryMapper,
                () => ppuCyclesAtAccess = machine.PPUCycles);
            machine = new Machine(mapper, new NESController(), new NESController());

            machine.Step();

            Assert.AreEqual(3 * 3 + 2, ppuCyclesAtAccess);
            Assert.AreEqual(4 * 3, machine.PPUCycles);
        }

        /// <summary>
        ///     The CPU checks for an NMI before the last cycle of an instruction. Enabling it happens in that last cycle,
        ///     so it's only seen by the next instruction and taken after that.
        ///
        ///     The PPU powers on with the vertical blank flag set
        /// </summary>
        [TestMethod]
        public void NMI_EnabledDuringVBlank_IsTakenAfterNextInstruction()
        {
            //LDA #$80, STA $2000, INX, INX, INX
            var machine = PowerOn(0xA9, 0x80, 0x8D, 0x00, 0x20, 0xE8, 0xE8, 0xE8);

            AssertSteps(machine, 2, 4, 2, 13, 2, 2);
        }

        [TestMethod]
        public void NMI_EnabledTwiceDuringVBlank_IsTakenOnce()
        {
            //LDA #$80, STA $2000, STA $2000, INX, INX, INX
            var machine = PowerOn(0xA9, 0x80, 0x8D, 0x00, 0x20, 0x8D, 0x00, 0x20, 0xE8, 0xE8, 0xE8);

            AssertSteps(machine, 2, 4, 4, 13, 2, 2, 2);
        }

        [TestMethod]
        public void NMI_ToggledDuringVBlank_IsTakenAgain()
        {
            //LDA #$80, LDX #$00, STA $2000, STX $2000, STA $2000, INX, INX
            var machine = PowerOn(0xA9, 0x80, 0xA2, 0x00, 0x8D, 0x00, 0x20, 0x8E, 0x00, 0x20, 0x8D, 0x00, 0x20, 0xE8, 0xE8);

            AssertSteps(machine, 2, 2, 4, 4, 13, 4, 2, 13, 2);
        }

        /// <summary>
        ///     Starts the frame counter of the APU, and returns how many cycles later the CPU is interrupted by it
        /// </summary>
        /// <param name="nops">Number of NOPs before the endless loop, which decides what cycles the CPU can be interrupted at</param>
        private static long CyclesUntilAPUIRQ(int nops)
        {
            //CLI, LDA #$00, STA $4017, the NOPs and a JMP to itself
            byte[] program = [0x58, 0xA9, 0x00, 0x8D, 0x17, 0x40, ..Enumerable.Repeat((byte)0xEA, nops), 0x4C, (byte)(6 + nops), 0xC0];
            var rom = TestRom.BuildProgram(program);
            rom[16 + 0x3FFF] = 0xD0; //IRQ Vector ($D000)
            var machine = new Machine(new NESCartridge(rom).MemoryMapper, new NESController(), new NESController());

            for (var i = 0; i < 3; i++)
                machine.Step();
            var start = machine.CPUCycles;

            //13 cycles are those of the interrupt and the RTI that's at $D000
            while (Step(machine) != 13)
                Assert.IsTrue(machine.CPUCycles < 40_000, "Not interrupted");

            return machine.CPUCycles - 13 - start;
        }

        /// <summary>
        ///     The CPU can only be interrupted between instructions, so it takes a loop at each of the 3 possible positions to
        ///     find the earliest cycle
        /// </summary>
        [TestMethod]
        public void IRQ_FromAPU_InterruptsCPUAtEndOfFrame()
        {
            var earliest = Enumerable.Range(0, 3).Min(CyclesUntilAPUIRQ);

            Assert.AreEqual(29_833, earliest);
        }

        /// <summary>
        ///     The MMC3 has a connection to the CPU's IRQ line as well
        /// </summary>
        [TestMethod]
        public void IRQ_FromCartridge_InterruptsCPUUntilAcknowledged()
        {
            var rom = TestRom.BuildProgram(
                0x58,                               //CLI
                0x8D, 0x01, 0xE0,                   //Enable the IRQ of the MMC3
                0xA9, 0x10,
                0x8D, 0x06, 0x20, 0x8D, 0x06, 0x20, //PPUADDR = $1010, which the MMC3 counts as a scanline
                0xEA, 0xEA, 0xEA);
            rom[6] |= 0x40;                         //Mapper 4
            rom[16 + 0x3FFF] = 0xD0;                //IRQ Vector ($D000)
            byte[] handler = [0x8D, 0x00, 0xE0, 0x40]; //Acknowledge it, RTI
            handler.CopyTo(rom, 16 + 0x1000);
            var machine = new Machine(new NESCartridge(rom).MemoryMapper, new NESController(), new NESController());

            //The NOP after the write still runs, then the IRQ takes 7 cycles along with 4 for the first instruction of the handler
            AssertSteps(machine, 2, 4, 2, 4, 4, 2, 11, 6, 2, 2);
        }

        /// <summary>
        ///     Plays a note the way a game does, and measures its pitch
        /// </summary>
        [TestMethod]
        public void Pulse_PlaysNoteAtTheRightPitch()
        {
            var rom = TestRom.BuildProgram(
                0xA9, 0x01, 0x8D, 0x15, 0x40, //Enable pulse 1
                0xA9, 0xBF, 0x8D, 0x00, 0x40, //50% duty cycle at full volume, until it's silenced
                0xA9, 0x08, 0x8D, 0x01, 0x40, //No sweep
                0xA9, 0xFD, 0x8D, 0x02, 0x40, //Period 253, which is an A of 440 Hz
                0xA9, 0x00, 0x8D, 0x03, 0x40,
                0x4C, 0x19, 0xC0);            //JMP to itself
            var output = new AudioOutput(framesPerSecond: 60);
            var machine = new Machine(new NESCartridge(rom).MemoryMapper, new NESController(), new NESController(), output);

            //The first frame is only a small part of one
            while (!machine.Step()) { }
            output.TakeSamples();

            for (var frame = 0; frame < 60; frame++)
                while (!machine.Step()) { }
            var samples = output.TakeSamples();

            var waves = samples.Zip(samples.Skip(1)).Count(pair => pair.First < 0 && pair.Second >= 0);
            Assert.AreEqual(440, waves, 1);
        }

        /// <summary>
        ///     Program that plays a sample over and over
        /// </summary>
        /// <param name="rate"></param>
        /// <param name="address">$C000 + this * 64</param>
        /// <param name="next">What to do in the meantime</param>
        private static byte[] PlaySample(byte rate, byte address, params byte[] next) =>
        [
            0xA9, (byte)(0x40 | rate), 0x8D, 0x10, 0x40, //Rate and loop
            0xA9, address, 0x8D, 0x12, 0x40,
            0xA9, 0x10, 0x8D, 0x15, 0x40,                //Start
            ..next
        ];

        /// <summary>
        ///     Number of steps in the program above
        /// </summary>
        private const int StepsBeforeSample = 6;

        /// <summary>
        ///     The CPU can't use the memory while the APU does. It's halted for 4 cycles, except for the first byte that's
        ///     requested at a better moment. Everything else goes on.
        ///
        ///     https://www.nesdev.org/wiki/DMA#DMC_DMA
        /// </summary>
        [TestMethod]
        public void DMC_HaltsCPUToReadSample()
        {
            //JMP to itself
            var machine = PowerOn(PlaySample(0x0F, 0x00, 0x4C, 0x0F, 0xC0));
            for (var i = 0; i < StepsBeforeSample; i++)
                machine.Step();

            var halts = new List<(long Cycle, long Length)>();
            while (machine.CPUCycles < 10_000)
            {
                var cycles = Step(machine);
                Assert.AreEqual((machine.CPUCycles - 4) * 3, machine.PPUCycles);
                if (cycles > 3)
                    halts.Add((machine.CPUCycles, cycles - 3));
            }

            Assert.AreEqual(3, halts[0].Length);
            Assert.IsTrue(halts.Count > 20);
            foreach (var halt in halts.Skip(1))
                Assert.AreEqual(4, halt.Length);

            //Each byte has 8 bits of 54 cycles each. The CPU only notices after the 3 cycles of the JMP.
            for (var i = 3; i < halts.Count; i++)
                Assert.AreEqual(54 * 8, halts[i].Cycle - halts[i - 1].Cycle, 3);
        }

        /// <summary>
        ///     The CPU can't be halted during a write. The byte is read once that's done, which happens to be a better moment.
        /// </summary>
        [TestMethod]
        [DataRow(new byte[] { 0x8D, 0x02, 0x20 }, true, DisplayName = "STA $2002")]
        [DataRow(new byte[] { 0x8D, 0x00, 0x02 }, true, DisplayName = "STA $0200")]
        [DataRow(new byte[] { 0xAD, 0x02, 0x20 }, false, DisplayName = "LDA $2002")]
        [DataRow(new byte[] { 0xAD, 0x00, 0x02 }, false, DisplayName = "LDA $0200")]
        public void DMC_WaitsForCPUToWrite(byte[] instruction, bool isWrite)
        {
            //The bytes don't take a multiple of the 7 cycles that this takes along with a JMP, so they're requested in each of them
            var machine = PowerOn(PlaySample(0x0F, 0x00, [..instruction, 0x4C, 0x0F, 0xC0]));
            for (var i = 0; i < StepsBeforeSample; i++)
                machine.Step();

            var halts = new List<long>();
            while (machine.CPUCycles < 100_000)
            {
                var cycles = Step(machine) + Step(machine);
                if (cycles > 7)
                    halts.Add(cycles - 7);
            }

            //The first byte always takes 3 cycles
            var expected = isWrite ? new long[] { 3, 4 } : [4];
            CollectionAssert.AreEquivalent(expected, halts.Skip(1).Distinct().ToArray());
        }

        /// <summary>
        ///     When the CPU is halted in the middle of an instruction, it accesses the PPU that much later
        /// </summary>
        [TestMethod]
        public void DMC_DelaysAccessOfPPURegisters()
        {
            //LDA $2002, JMP to it
            var program = PlaySample(0x0F, 0x00, 0xAD, 0x02, 0x20, 0x4C, 0x0F, 0xC0);
            var accesses = 0;
            Machine machine = null;
            machine = new Machine(new PPUAccessProbe(new NESCartridge(TestRom.BuildProgram(program)).MemoryMapper, () =>
            {
                accesses++;

                //The console starts at cycle 4, and the 4th cycle of the LDA isn't counted yet
                Assert.AreEqual((machine.CPUCycles - 4 + 3) * 3 + 2, machine.PPUCycles, $"Access {accesses}");
            }), new NESController(), new NESController());

            while (machine.CPUCycles < 10_000)
                machine.Step();

            Assert.IsTrue(accesses > 1_000);
        }

        /// <summary>
        ///     Plays a sample of one byte that goes up 4 times and then down again, which makes a wave
        /// </summary>
        [TestMethod]
        public void DMC_PlaysSampleFromCartridge()
        {
            var rom = TestRom.BuildProgram(PlaySample(0x00, 0x01, 0x4C, 0x0F, 0xC0));
            rom[16 + 0x40] = 0x0F;
            var output = new AudioOutput(framesPerSecond: 60);
            var machine = new Machine(new NESCartridge(rom).MemoryMapper, new NESController(), new NESController(), output);

            while (!machine.Step()) { }
            output.TakeSamples();

            for (var frame = 0; frame < 60; frame++)
                while (!machine.Step()) { }
            var samples = output.TakeSamples();

            //1,789,773 Hz / (428 * 8)
            var waves = samples.Zip(samples.Skip(1)).Count(pair => pair.First < 0 && pair.Second >= 0);
            Assert.AreEqual(523, waves, 1);
        }

        /// <summary>
        ///     Both kinds of DMA can be in progress at once. The CPU is halted already, so that saves the DMC most of its cycles,
        ///     but the sprites have to wait while it reads and then until it's their turn again.
        ///
        ///     https://www.nesdev.org/wiki/DMA#DMC_DMA_during_OAM_DMA
        /// </summary>
        [TestMethod]
        [DataRow(new byte[] { }, DisplayName = "513 cycles")]
        [DataRow(new byte[] { 0x85, 0x10 }, DisplayName = "514 cycles")]
        public void DMC_DuringOAMDMA_HaltsCPUForFewerCycles(byte[] oddInstruction)
        {
            var cycles = new List<long>();

            //The more NOPs, the later the OAM DMA is compared to the byte that's read. It ends before that at first, and later
            //starts after it.
            for (var nops = 1_100; nops < 1_720; nops++)
            {
                //LDA #$02, the NOPs, STA $4014, STA $2002
                var program = PlaySample(0x00, 0x00, [
                    ..oddInstruction, 0xA9, 0x02, ..Enumerable.Repeat((byte)0xEA, nops), 0x8D, 0x14, 0x40, 0x8D, 0x02, 0x20]);
                var end = 0L;
                Machine machine = null;
                machine = new Machine(new PPUAccessProbe(new NESCartridge(TestRom.BuildProgram(program)).MemoryMapper,
                    () => end = machine.CPUCycles), new NESController(), new NESController());

                for (var i = 0; i < StepsBeforeSample + oddInstruction.Length / 2 + 1 + nops; i++)
                    machine.Step();
                var start = machine.CPUCycles;
                while (end == 0)
                    machine.Step();

                cycles.Add(end - start);
            }

            //Before the OAM DMA and after it, reading takes the usual 4 cycles
            var extraCycles = cycles.Select(count => count - cycles[0]).ToArray();
            var changes = extraCycles.Where((extra, i) => i == 0 || extra != extraCycles[i - 1]).ToArray();
            CollectionAssert.AreEqual(new long[] { 0, 4, 3, 1, 2, 4, 0 }, changes, string.Join(", ", changes));
        }

        /// <summary>
        ///     The interrupt comes with the last byte, which here is also the first
        /// </summary>
        [TestMethod]
        public void IRQ_FromDMC_InterruptsCPU()
        {
            var rom = TestRom.BuildProgram(
                0xA9, 0x40, 0x8D, 0x17, 0x40, //No IRQ from the frame counter
                0xA9, 0x80, 0x8D, 0x10, 0x40, //Enable that of the DMC
                0xA9, 0x10, 0x8D, 0x15, 0x40, //Start
                0x58,                         //CLI
                0xEA, 0xEA, 0xEA);
            rom[16 + 0x3FFF] = 0xD0;          //IRQ Vector ($D000)
            var machine = new Machine(new NESCartridge(rom).MemoryMapper, new NESController(), new NESController());

            //The CLI and the first NOP take 3 cycles longer, as the byte is read. The next one sees the IRQ.
            AssertSteps(machine, 2, 4, 2, 4, 2, 4, 2, 5, 13);
        }

        /// <summary>
        ///     Copies a page of CPU memory, starting at OAMADDR
        /// </summary>
        [TestMethod]
        [DataRow(0)]
        [DataRow(4)]
        public void OAMDMA_CopiesPageToOAM(int oamAddress)
        {
            //LDA #oamAddress; STA $2003; LDA #$C1; STA $4014
            var rom = TestRom.BuildProgram(0xA9, (byte)oamAddress, 0x8D, 0x03, 0x20, 0xA9, 0xC1, 0x8D, 0x14, 0x40);
            for (var i = 0; i < 256; i++)
                rom[16 + 0x100 + i] = (byte)(255 - i);
            var mapper = new NESCartridge(rom).MemoryMapper;
            var machine = new Machine(mapper, new NESController(), new NESController());

            for (var i = 0; i < 4; i++)
                machine.Step();

            for (var i = 0; i < 256; i++)
            {
                mapper.WriteByte(0x2003, (byte)(oamAddress + i));
                var expected = i % 4 == 2 ? (255 - i) & 0xE3 : 255 - i;
                Assert.AreEqual((byte)expected, mapper.ReadByte(0x2004), $"Byte {i}");
            }
        }

        /// <summary>
        ///     Passes everything on to another mapper, and reports each time a PPU register is accessed
        /// </summary>
        private class PPUAccessProbe(IMapper mapper, Action onAccess) : IMapper
        {
            public NametableMirroring NametableMirroring
            {
                get => mapper.NametableMirroring;
                set => mapper.NametableMirroring = value;
            }

            public byte ReadByte(int offset)
            {
                if (offset is >= 0x2000 and <= 0x3FFF) onAccess();
                return mapper.ReadByte(offset);
            }

            public void WriteByte(int offset, byte data)
            {
                if (offset is >= 0x2000 and <= 0x3FFF) onAccess();
                mapper.WriteByte(offset, data);
            }

            public void WriteConsecutiveByte(int offset, byte data) => WriteByte(offset, data);

            public bool IRQ => mapper.IRQ;

            public void WatchPPUAddress(int address, bool isRead, long cycle) => mapper.WatchPPUAddress(address, isRead, cycle);

            public byte ReadNametable(int address, byte[] vram) => mapper.ReadNametable(address, vram);

            public void WriteNametable(int address, byte data, byte[] vram) => mapper.WriteNametable(address, data, vram);

            public void RegisterReadInterceptor(MapperBase.ReadInterceptor readInterceptor, int offset) =>
                mapper.RegisterReadInterceptor(readInterceptor, offset);

            public void RegisterReadInterceptor(MapperBase.ReadInterceptor readInterceptor, int offsetStart, int offsetEnd) =>
                mapper.RegisterReadInterceptor(readInterceptor, offsetStart, offsetEnd);

            public void RegisterWriteInterceptor(MapperBase.WriteInterceptor writeInterceptor, int offset) =>
                mapper.RegisterWriteInterceptor(writeInterceptor, offset);

            public void RegisterWriteInterceptor(MapperBase.WriteInterceptor writeInterceptor, int offsetStart, int offsetEnd) =>
                mapper.RegisterWriteInterceptor(writeInterceptor, offsetStart, offsetEnd);
        }
    }
}
