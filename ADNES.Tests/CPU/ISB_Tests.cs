using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for ISB Opcode, which is undocumented and does an INC then SBC
    ///     https://www.nesdev.org/wiki/Programming_with_unofficial_opcodes
    /// </summary>
    [TestClass]
    public class ISB_Tests
    {
        [TestMethod]
        [DataRow(0x10, 0x04, true, 0x05, 0x0B, true, false, false)]
        [DataRow(0x10, 0x0F, true, 0x10, 0x00, true, true, false)]
        [DataRow(0x10, 0xFF, false, 0x00, 0x0F, true, false, false)]
        public void ISB_ChangesMemoryAndAccumulator(int a, int memory, bool carryIn, int expectedMemory, int expectedA, bool carry, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xE7, 0x10], null)) { A = (byte)a };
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
        [DataRow(0xE7, 5, DisplayName = "Zero Page")]
        [DataRow(0xF7, 6, DisplayName = "Zero Page, X")]
        [DataRow(0xEF, 6, DisplayName = "Absolute")]
        [DataRow(0xFF, 7, DisplayName = "Absolute, X")]
        [DataRow(0xFB, 7, DisplayName = "Absolute, Y")]
        [DataRow(0xE3, 8, DisplayName = "(Indirect, X)")]
        [DataRow(0xF3, 8, DisplayName = "(Indirect), Y")]
        public void ISB_EveryAddressingMode(int opcode, int expectedCycles)
        {
            var isIndexed = opcode % 0x20 >= 0x10;
            var operand = (byte)((opcode % 0x20) switch
            {
                0x03 => 0x1D, //Pointer at $20, 3 bytes after it with X
                0x13 => 0x22, //Pointer at $22
                _ => isIndexed ? 0x0D : 0x10
            });
            var cpu = new Core(new NROM([(byte)opcode, operand, 0x00], null)) { A = 0x10, X = 0x03, Y = 0x03 };
            cpu.CPUMemory.WriteByte(0x10, 0x04);
            cpu.CPUMemory.WriteByte(0x20, 0x10);
            cpu.CPUMemory.WriteByte(0x22, 0x0D);
            cpu.Status.Carry = true;

            cpu.Tick();

            Assert.AreEqual(0x05, cpu.CPUMemory.ReadByte(0x10));
            Assert.AreEqual(0x0B, cpu.A);
            Assert.AreEqual(expectedCycles, cpu.Cycles);
        }
    }
}
