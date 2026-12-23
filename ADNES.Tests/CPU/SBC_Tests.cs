using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for SBC Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#SBC
    /// </summary>
    [TestClass]
    public class SBC_Tests
    {
        /// <summary>
        ///     Carry works as an inverted borrow: it has to be set to subtract the exact value, and is cleared if the result
        ///     is less than 0
        /// </summary>
        [TestMethod]
        [DataRow(0x05, 0x03, true, 0x02, true, false, false, false)]
        [DataRow(0x05, 0x03, false, 0x01, true, false, false, false, DisplayName = "With borrow")]
        [DataRow(0x05, 0x05, true, 0x00, true, true, false, false, DisplayName = "Zero")]
        [DataRow(0x05, 0x05, false, 0xFF, false, false, true, false, DisplayName = "Borrow goes below 0")]
        [DataRow(0x05, 0x06, true, 0xFF, false, false, true, false, DisplayName = "Below 0")]
        [DataRow(0x80, 0x01, true, 0x7F, true, false, false, true, DisplayName = "-128 - 1 overflows")]
        [DataRow(0x7F, 0xFF, true, 0x80, false, false, true, true, DisplayName = "127 - -1 overflows")]
        public void SBC_SubtractsOperandAndBorrow(int a, int operand, bool carryIn, int expected, bool carry, bool zero, bool negative, bool overflow)
        {
            var cpu = new Core(new NROM([0xE9, (byte)operand], null)) { A = (byte)a };
            cpu.Status.Carry = carryIn;

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            Assert.AreEqual(carry, cpu.Status.Carry, "Carry");
            Assert.AreEqual(zero, cpu.Status.Zero, "Zero");
            Assert.AreEqual(negative, cpu.Status.Negative, "Negative");
            Assert.AreEqual(overflow, cpu.Status.Overflow, "Overflow");
        }

        /// <summary>
        ///     $EB is an undocumented duplicate
        /// </summary>
        [TestMethod]
        [DataRow(0xE9)]
        [DataRow(0xEB)]
        public void SBC_EveryCombination(int opcode)
        {
            var mapper = new RAMCartridge([(byte)opcode, 0x00]);
            var cpu = new Core(mapper);

            for (var a = 0; a <= 0xFF; a++)
            {
                for (var operand = 0; operand <= 0xFF; operand++)
                {
                    for (var borrow = 0; borrow <= 1; borrow++)
                    {
                        mapper.WriteByte(0xC001, (byte)operand);
                        cpu.PC = 0xC000;
                        cpu.A = (byte)a;
                        cpu.Status.Carry = borrow == 0;

                        cpu.Tick();

                        //A signed result only fits if it has the sign that's expected from the signs of both values
                        var result = (byte)(a - operand - borrow);
                        var overflow = (a >= 0x80) != (operand >= 0x80) && (result >= 0x80) != (a >= 0x80);

                        if (cpu.A != result || cpu.Status.Carry != a >= operand + borrow || cpu.Status.Overflow != overflow ||
                            cpu.Status.Zero != (result == 0) || cpu.Status.Negative != result >= 0x80)
                            Assert.Fail($"{a:X2} - {operand:X2} - {borrow}: {cpu.A:X2} {cpu.Status}");
                    }
                }
            }
        }

        [TestMethod]
        public void SBC_ZeroPage()
        {
            var cpu = new Core(new NROM([0xE5, 0x10], null)) { A = 0x05 };
            cpu.CPUMemory.WriteByte(0x10, 0x03);
            cpu.Status.Carry = true;

            cpu.Tick();

            Assert.AreEqual(0x02, cpu.A);
        }
    }
}
