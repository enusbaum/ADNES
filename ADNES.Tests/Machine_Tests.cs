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
    }
}
