using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for SLO Opcode, which is undocumented and does an ASL then ORA
    ///     https://www.nesdev.org/wiki/Programming_with_unofficial_opcodes
    /// </summary>
    [TestClass]
    public class SLO_Tests
    {
        [TestMethod]
        [DataRow(0x01, 0x81, false, 0x02, 0x03, true, false, false)]
        [DataRow(0x80, 0x20, false, 0x40, 0xC0, false, false, true)]
        [DataRow(0x43, 0x21, false, 0x42, 0x43, false, false, false, DisplayName = "Bits set in both stay set")]
        [DataRow(0x00, 0x80, true, 0x00, 0x00, true, true, false)]
        public void SLO_ChangesMemoryAndAccumulator(int a, int memory, bool carryIn, int expectedMemory, int expectedA, bool carry, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0x07, 0x10], null)) { A = (byte)a };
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
        [DataRow(0x07, 5, DisplayName = "Zero Page")]
        [DataRow(0x17, 6, DisplayName = "Zero Page, X")]
        [DataRow(0x0F, 6, DisplayName = "Absolute")]
        [DataRow(0x1F, 7, DisplayName = "Absolute, X")]
        [DataRow(0x1B, 7, DisplayName = "Absolute, Y")]
        [DataRow(0x03, 8, DisplayName = "(Indirect, X)")]
        [DataRow(0x13, 8, DisplayName = "(Indirect), Y")]
        public void SLO_EveryAddressingMode(int opcode, int expectedCycles)
        {
            var isIndexed = opcode % 0x20 >= 0x10;
            var operand = (byte)((opcode % 0x20) switch
            {
                0x03 => 0x1D, //Pointer at $20, 3 bytes after it with X
                0x13 => 0x22, //Pointer at $22
                _ => isIndexed ? 0x0D : 0x10
            });
            var cpu = new Core(new NROM([(byte)opcode, operand, 0x00], null)) { A = 0x01, X = 0x03, Y = 0x03 };
            cpu.CPUMemory.WriteByte(0x10, 0x81);
            cpu.CPUMemory.WriteByte(0x20, 0x10);
            cpu.CPUMemory.WriteByte(0x22, 0x0D);
            cpu.Status.Carry = false;

            cpu.Tick();

            Assert.AreEqual(0x02, cpu.CPUMemory.ReadByte(0x10));
            Assert.AreEqual(0x03, cpu.A);
            Assert.AreEqual(expectedCycles, cpu.Cycles);
        }
    }
}
