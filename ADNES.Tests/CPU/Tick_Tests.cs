using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the number of cycles reported by Tick(), which is what keeps the PPU in step with the CPU
    /// </summary>
    [TestClass]
    public class Tick_Tests
    {
        [TestMethod]
        public void Tick_BranchNotTaken_Returns2Cycles()
        {
            //BCC +$0A
            var cpu = new Core(new NROM([0x90, 0x0A], null));
            cpu.Status.Carry = true;

            Assert.AreEqual(2, cpu.Tick());
            Assert.AreEqual(2, cpu.Cycles);
        }

        [TestMethod]
        [DataRow(0x90, DisplayName = "BCC")]
        [DataRow(0xD0, DisplayName = "BNE")]
        [DataRow(0x10, DisplayName = "BPL")]
        [DataRow(0x50, DisplayName = "BVC")]
        public void Tick_BranchTaken_Returns3Cycles(int opcode)
        {
            var cpu = new Core(new NROM([(byte)opcode, 0x0A], null));

            Assert.AreEqual(3, cpu.Tick());
            Assert.AreEqual(3, cpu.Cycles);
        }

        [TestMethod]
        public void Tick_BranchTakenAcrossPage_Returns4Cycles()
        {
            //BCC -$10 at $C000, which lands at $BFF2
            var cpu = new Core(new NROM([0x90, 0xF0], null));

            Assert.AreEqual(4, cpu.Tick());
            Assert.AreEqual(4, cpu.Cycles);
        }

        [TestMethod]
        [DataRow((byte)0x0F, 4, DisplayName = "Same page")]
        [DataRow((byte)0x10, 5, DisplayName = "Next page")]
        public void Tick_LDAAbsoluteX_AddsCycleOnlyWhenCrossingPage(byte x, int expected)
        {
            //LDA $02F0,X
            var cpu = new Core(new NROM([0xBD, 0xF0, 0x02], null)) { X = x };

            Assert.AreEqual(expected, cpu.Tick());
            Assert.AreEqual(expected, cpu.Cycles);
        }

        [TestMethod]
        public void Tick_NMI_Adds7Cycles()
        {
            //NOP
            var cpu = new Core(new NROM([0xEA], null)) { NMI = true };
            cpu.CPUMemory.WriteByte(0xFFFB, 0xC0);

            Assert.AreEqual(9, cpu.Tick());
            Assert.AreEqual(9, cpu.Cycles);
        }

        [TestMethod]
        public void Tick_Multiple_ReturnsTotalCycles()
        {
            //NOP, BCC +$00, NOP
            var cpu = new Core(new NROM([0xEA, 0x90, 0x00, 0xEA], null));

            Assert.AreEqual(7, cpu.Tick(3));
        }
    }
}
