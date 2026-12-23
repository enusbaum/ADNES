using ADNES.Cartridge;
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
            new(new NESCartridge(TestRom.BuildProgram(program)).MemoryMapper, new NESController());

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
            //The PPU doesn't intercept reads of $2000 since it's write only, which leaves it available for the test
            var mapper = new NESCartridge(TestRom.BuildProgram([0xA2, 0x01, ..program])).MemoryMapper;
            var ppuCyclesAtAccess = 0L;
            Machine machine = null;
            mapper.RegisterReadInterceptor(_ => { ppuCyclesAtAccess = machine.PPUCycles; return 0; }, 0x2000);
            mapper.RegisterReadInterceptor(_ => { ppuCyclesAtAccess = machine.PPUCycles; return 0; }, 0x2001);
            machine = new Machine(mapper, new NESController());
            machine.Step();
            var start = machine.PPUCycles;

            machine.Step();

            Assert.AreEqual(cyclesBeforeAccess * 3 + 2, ppuCyclesAtAccess - start);
            Assert.AreEqual((cyclesBeforeAccess + 1) * 3, machine.PPUCycles - start);
        }

        [TestMethod]
        public void PPURegisterWrite_PPUHasCaughtUp()
        {
            //STA $2002, which the PPU doesn't intercept since it's read only
            var mapper = new NESCartridge(TestRom.BuildProgram(0x8D, 0x02, 0x20)).MemoryMapper;
            var ppuCyclesAtAccess = 0L;
            Machine machine = null;
            mapper.RegisterWriteInterceptor((_, _) => ppuCyclesAtAccess = machine.PPUCycles, 0x2002);
            machine = new Machine(mapper, new NESController());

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
    }
}
