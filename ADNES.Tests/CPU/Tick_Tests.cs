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
        [DataRow(0xC0FD, (byte)0x01, 0xC100, 4, DisplayName = "Target is on the page after the next instruction")]
        [DataRow(0xC0FE, (byte)0x01, 0xC101, 3, DisplayName = "Branch is at the end of a page, target is on the same page as the next instruction")]
        [DataRow(0xC0FE, (byte)0x10, 0xC110, 3, DisplayName = "Branch is at the end of a page, target is further into the next page")]
        [DataRow(0xC0FE, (byte)0xFF, 0xC0FF, 4, DisplayName = "Backwards from the next page to the page of the branch")]
        [DataRow(0xC100, (byte)0xFE, 0xC100, 3, DisplayName = "Backwards to itself at the start of a page")]
        [DataRow(0xC100, (byte)0xFD, 0xC0FF, 4, DisplayName = "Backwards to the previous page")]
        public void Tick_BranchTaken_PageCrossingIsRelativeToNextInstruction(int address, byte offset, int target, int expected)
        {
            //BCC
            var cpu = new Core(new RAMCartridge(new byte[1])) { PC = address };
            cpu.CPUMemory.WriteByte(address, 0x90);
            cpu.CPUMemory.WriteByte(address + 1, offset);

            Assert.AreEqual(expected, cpu.Tick());
            Assert.AreEqual(target, cpu.PC);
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
            var cpu = new Core(new RAMCartridge([0xEA])) { NMI = true };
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
