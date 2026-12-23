using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for DCP Opcode, which is undocumented and does an DEC then CMP
    ///     https://www.nesdev.org/wiki/Programming_with_unofficial_opcodes
    /// </summary>
    [TestClass]
    public class DCP_Tests
    {
        [TestMethod]
        [DataRow(0x10, 0x11, false, 0x10, 0x10, true, true, false)]
        [DataRow(0x10, 0x12, true, 0x11, 0x10, false, false, true)]
        [DataRow(0x10, 0x00, true, 0xFF, 0x10, false, false, false)]
        public void DCP_ChangesMemoryAndAccumulator(int a, int memory, bool carryIn, int expectedMemory, int expectedA, bool carry, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xC7, 0x10], null)) { A = (byte)a };
            cpu.CPUMemory.WriteByte(0x10, (byte)memory);
            cpu.Status.Carry = carryIn;

            cpu.Tick();

            Assert.AreEqual((byte)expectedMemory, cpu.CPUMemory.ReadByte(0x10));
            Assert.AreEqual((byte)expectedA, cpu.A);
            Assert.AreEqual(carry, cpu.Status.Carry, "Carry");
            Assert.AreEqual(zero, cpu.Status.Zero, "Zero");
            Assert.AreEqual(negative, cpu.Status.Negative, "Negative");
        }

        /// <summary>
        ///     Every mode ends up at address $0010
        /// </summary>
        [TestMethod]
        [DataRow(0xC7, 5, DisplayName = "Zero Page")]
        [DataRow(0xD7, 6, DisplayName = "Zero Page, X")]
        [DataRow(0xCF, 6, DisplayName = "Absolute")]
        [DataRow(0xDF, 7, DisplayName = "Absolute, X")]
        [DataRow(0xDB, 7, DisplayName = "Absolute, Y")]
        [DataRow(0xC3, 8, DisplayName = "(Indirect, X)")]
        [DataRow(0xD3, 8, DisplayName = "(Indirect), Y")]
        public void DCP_EveryAddressingMode(int opcode, int expectedCycles)
        {
            var isIndexed = opcode % 0x20 >= 0x10;
            var operand = (byte)((opcode % 0x20) switch
            {
                0x03 => 0x1D, //Pointer at $20, 3 bytes after it with X
                0x13 => 0x22, //Pointer at $22
                _ => isIndexed ? 0x0D : 0x10
            });
            var cpu = new Core(new NROM([(byte)opcode, operand, 0x00], null)) { A = 0x10, X = 0x03, Y = 0x03 };
            cpu.CPUMemory.WriteByte(0x10, 0x11);
            cpu.CPUMemory.WriteByte(0x20, 0x10);
            cpu.CPUMemory.WriteByte(0x22, 0x0D);
            cpu.Status.Carry = false;

            cpu.Tick();

            Assert.AreEqual(0x10, cpu.CPUMemory.ReadByte(0x10));
            Assert.AreEqual(0x10, cpu.A);
            Assert.AreEqual(expectedCycles, cpu.Cycles);
        }
    }
}
