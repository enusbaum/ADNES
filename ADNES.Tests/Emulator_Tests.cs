using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests
{
    /// <summary>
    ///     Unit Tests for the timing and communication between the CPU and PPU
    /// </summary>
    [TestClass]
    public class Emulator_Tests
    {
        /// <summary>
        ///     Creates an Emulator that's powered on with the given program at $C000, but not running
        /// </summary>
        private static Emulator PowerOn(params byte[] program)
        {
            var emulator = new Emulator(TestRom.BuildProgram(program), _ => { });
            emulator.PowerOn();
            return emulator;
        }

        /// <summary>
        ///     Steps the Emulator and returns the number of CPU cycles that elapsed
        /// </summary>
        private static long Step(Emulator emulator)
        {
            var start = emulator.TotalCPUCycles;
            emulator.Step();
            return emulator.TotalCPUCycles - start;
        }

        [TestMethod]
        public void Step_BranchTaken_TicksPPU3TimesPerCPUCycle()
        {
            //BCC +$00
            var emulator = PowerOn(0x90, 0x00);

            Assert.AreEqual(3, Step(emulator));
            Assert.AreEqual(9, emulator.TotalPPUCycles);
        }

        [TestMethod]
        public void OAMDMA_OnEvenCycle_IdlesCPUFor513Cycles()
        {
            //LDA #$02, STA $4014, STA $0200
            var emulator = PowerOn(0xA9, 0x02, 0x8D, 0x14, 0x40, 0x8D, 0x00, 0x02);
            emulator.Step();
            emulator.Step();

            for (var i = 0; i < 513; i++)
                Assert.AreEqual(1, Step(emulator), $"Idle cycle {i}");

            Assert.AreNotEqual(1, Step(emulator));
        }

        [TestMethod]
        public void OAMDMA_OnOddCycle_IdlesCPUFor514Cycles()
        {
            //LDA #$02, STA $10, STA $4014, STA $0200
            var emulator = PowerOn(0xA9, 0x02, 0x85, 0x10, 0x8D, 0x14, 0x40, 0x8D, 0x00, 0x02);
            emulator.Step();
            emulator.Step();
            emulator.Step();

            for (var i = 0; i < 514; i++)
                Assert.AreEqual(1, Step(emulator), $"Idle cycle {i}");

            Assert.AreNotEqual(1, Step(emulator));
        }

        [TestMethod]
        public void OAMDMA_DoesNotChangeTimingOfLaterInstructions()
        {
            //LDA #$02, STA $4014, STA $0200
            var emulator = PowerOn(0xA9, 0x02, 0x8D, 0x14, 0x40, 0x8D, 0x00, 0x02);
            emulator.Step();
            Assert.AreEqual(4, Step(emulator));

            for (var i = 0; i < 513; i++)
                emulator.Step();

            Assert.AreEqual(4, Step(emulator));
        }
    }
}
