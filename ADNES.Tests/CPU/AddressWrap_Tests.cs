using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for addresses that wrap from $FFFF back around to $0000, and the other way
    /// </summary>
    [TestClass]
    public class AddressWrap_Tests
    {
        [TestMethod]
        [DataRow((byte)0xBD, 0xFFFF, (byte)0x02, 0x0001, DisplayName = "LDA $FFFF,X")]
        [DataRow((byte)0xBD, 0xFF80, (byte)0xFF, 0x007F, DisplayName = "LDA $FF80,X")]
        [DataRow((byte)0xB9, 0xFFFE, (byte)0x03, 0x0001, DisplayName = "LDA $FFFE,Y")]
        [DataRow((byte)0xB9, 0xFFFF, (byte)0x02, 0x0001, DisplayName = "LDA $FFFF,Y")]
        [DataRow((byte)0xB9, 0xFFFF, (byte)0x00, 0xFFFF, DisplayName = "LDA $FFFF,Y with Y = 0")]
        public void LDA_AbsoluteIndexed_Wraps(byte opcode, int baseAddress, byte index, int expectedAddress)
        {
            var cpu = new Core(new RAMCartridge([opcode, (byte)baseAddress, (byte)(baseAddress >> 8)])) { X = index, Y = index };
            cpu.CPUMemory.WriteByte(expectedAddress, 0x55);

            cpu.Tick();

            Assert.AreEqual(0x55, cpu.A);
        }

        [TestMethod]
        [DataRow(0xFFFE, (byte)0x03, 0x0001)]
        [DataRow(0xFFFF, (byte)0x02, 0x0001)]
        [DataRow(0xFFFF, (byte)0x00, 0xFFFF)]
        public void LDA_IndirectIndexed_Wraps(int pointer, byte y, int expectedAddress)
        {
            //LDA ($10),Y
            var cpu = new Core(new RAMCartridge([0xB1, 0x10])) { Y = y };
            cpu.CPUMemory.WriteByte(0x10, (byte)pointer);
            cpu.CPUMemory.WriteByte(0x11, (byte)(pointer >> 8));
            cpu.CPUMemory.WriteByte(expectedAddress, 0x55);

            cpu.Tick();

            Assert.AreEqual(0x55, cpu.A);
        }

        [TestMethod]
        public void STA_AbsoluteX_Wraps()
        {
            //STA $FFFF,X
            var cpu = new Core(new NROM([0x9D, 0xFF, 0xFF], null)) { A = 0x55, X = 0x11 };

            cpu.Tick();

            Assert.AreEqual(0x55, cpu.CPUMemory.ReadByte(0x0010));
        }

        [TestMethod]
        public void PC_WrapsAfterLastInstruction()
        {
            //NOP at $FFFF
            var cpu = new Core(new RAMCartridge(new byte[1])) { PC = 0xFFFF };
            cpu.CPUMemory.WriteByte(0xFFFF, 0xEA);

            //A BRK would end up at the same address, but takes longer
            Assert.AreEqual(2, cpu.Tick());
            Assert.AreEqual(0x0000, cpu.PC);
        }

        [TestMethod]
        public void PC_OperandWraps()
        {
            //LDA $0234 at $FFFE, with the high byte of the address at $0000
            var cpu = new Core(new RAMCartridge(new byte[1])) { PC = 0xFFFE };
            cpu.CPUMemory.WriteByte(0xFFFE, 0xAD);
            cpu.CPUMemory.WriteByte(0xFFFF, 0x34);
            cpu.CPUMemory.WriteByte(0x0000, 0x02);
            cpu.CPUMemory.WriteByte(0x0234, 0x55);

            cpu.Tick();

            Assert.AreEqual(0x55, cpu.A);
            Assert.AreEqual(0x0001, cpu.PC);
        }

        [TestMethod]
        [DataRow(0xFFF0, (byte)0x20, 0x0012, DisplayName = "Forward")]
        [DataRow(0x0010, (byte)0x80, 0xFF92, DisplayName = "Backward")]
        public void PC_BranchWraps(int address, byte offset, int expected)
        {
            //BCC
            var cpu = new Core(new RAMCartridge(new byte[1])) { PC = address };
            cpu.CPUMemory.WriteByte(address, 0x90);
            cpu.CPUMemory.WriteByte(address + 1, offset);

            cpu.Tick();

            Assert.AreEqual(expected, cpu.PC);
        }

        /// <summary>
        ///     Indexing never leaves the zero page
        /// </summary>
        [TestMethod]
        [DataRow(0xB5, DisplayName = "LDA $F0,X")]
        [DataRow(0xB6, DisplayName = "LDX $F0,Y")]
        public void ZeroPageIndexed_StaysInZeroPage(int opcode)
        {
            var cpu = new Core(new NROM([(byte)opcode, 0xF0], null)) { X = 0x20, Y = 0x20 };
            cpu.CPUMemory.WriteByte(0x10, 0x42);
            cpu.CPUMemory.WriteByte(0x110, 0x99);

            cpu.Tick();

            Assert.AreEqual(0x42, opcode == 0xB5 ? cpu.A : cpu.X);
        }

        /// <summary>
        ///     A pointer at $FF continues at $00 instead of $100
        /// </summary>
        [TestMethod]
        [DataRow((byte)0xA1, (byte)0xF0, 0x1200, DisplayName = "LDA ($F0,X)")]
        [DataRow((byte)0xB1, (byte)0xFF, 0x120F, DisplayName = "LDA ($FF),Y")]
        [DataRow((byte)0xB3, (byte)0xFF, 0x120F, DisplayName = "LAX ($FF),Y")]
        public void ZeroPagePointer_StaysInZeroPage(byte opcode, byte operand, int expectedAddress)
        {
            var cpu = new Core(new NROM([opcode, operand], null)) { X = 0x0F, Y = 0x0F };
            cpu.CPUMemory.WriteByte(0xFF, 0x00);
            cpu.CPUMemory.WriteByte(0x00, 0x12);
            cpu.CPUMemory.WriteByte(0x100, 0x05);
            cpu.CPUMemory.WriteByte(expectedAddress, 0x42);

            cpu.Tick();

            Assert.AreEqual(0x42, cpu.A);
        }
    }
}
