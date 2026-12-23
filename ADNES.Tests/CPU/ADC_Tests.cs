using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for ADC Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#ADC
    /// </summary>
    [TestClass]
    public class ADC_Tests
    {
        [TestMethod]
        public void ADC_Immediate()
        {
            var mapper = new NROM([0x69, 0x01], null);
            var memory = new Memory(mapper, null);
            var cpu = new Core(mapper);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(2u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_Immediate_Carry()
        {
            var mapper = new NROM([0x69, 0x02], null);
            var memory = new Memory(mapper, null);
            var cpu = new Core(mapper) { A = 0xFF };
            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0xff, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(2u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(true, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_Immediate_Carry_Zero()
        {
            var mapper = new NROM([0x69, 0x81], null);
            var memory = new Memory(mapper, null);
            var cpu = new Core(mapper) { A = 0x7F };

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x7f, cpu.A);
            Assert.AreEqual(0x00, cpu.A);

            //Verify Cycles
            Assert.AreEqual(2u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(true, cpu.Status.Zero);
            Assert.AreEqual(true, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_ZeroPage()
        {
            var mapper = new NROM([0x65, 0x00], null);
            var cpu = new Core(mapper);
            cpu.CPUMemory.WriteByte(0x00, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(3u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_ZeroPageX()
        {
            var mapper = new NROM([0x75, 0x00], null);
            var cpu = new Core(mapper) { X = 1 };
            cpu.CPUMemory.WriteByte(0x01, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(4u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_Absolute()
        {
            var mapper = new NROM(new byte[] { 0x6D, 0x03, 0xC0, 0x01 }, null);
            var cpu = new Core(mapper);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(4u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_AbsoluteX()
        {
            var mapper = new NROM(new byte[] { 0x7D, 0x02, 0xC0, 0x01 }, null);
            var cpu = new Core(mapper) { A = 0, X = 1 };

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(4u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_AbsoluteX_PageBoundary()
        {
            var mapper = new NROM(new byte[] { 0x7D, 0x01, 0x00 }, null);
            var cpu = new Core(mapper) { A = 0, X = 0xFF };
            cpu.CPUMemory.WriteByte(0x0100, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(5u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_AbsoluteY()
        {
            var mapper = new NROM(new byte[] { 0x79, 0x02, 0xC0, 0x01 }, null);
            var cpu = new Core(mapper) { A = 0, Y = 1 };

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(4u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_AbsoluteY_PageBoundary()
        {
            var mapper = new NROM(new byte[] { 0x79, 0x01, 0x00 }, null);
            var cpu = new Core(mapper) { A = 0, Y = 0xFF };
            cpu.CPUMemory.WriteByte(0x100, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(5u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_IndexedIndirect()
        {
            var mapper = new NROM(new byte[] { 0x61, 0x00 }, null);
            var cpu = new Core(mapper) { A = 0, X = 1 };
            cpu.CPUMemory.WriteByte(0x00, 0x00);
            cpu.CPUMemory.WriteByte(0x01, 0x03);
            cpu.CPUMemory.WriteByte(0x02, 0x00);
            cpu.CPUMemory.WriteByte(0x03, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(6u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_IndirectIndexed()
        {
            var mapper = new NROM(new byte[] { 0x71, 0x00 }, null);
            var cpu = new Core(mapper) { A = 0, Y = 1 };
            cpu.CPUMemory.WriteByte(0x00, 0x01);
            cpu.CPUMemory.WriteByte(0x01, 0x00);
            cpu.CPUMemory.WriteByte(0x02, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(5u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        public void ADC_IndirectIndexed_PageBoundary()
        {
            var mapper = new NROM(new byte[] { 0x71, 0x00 }, null);
            var cpu = new Core(mapper) { A = 0, Y = 0x01 };
            cpu.CPUMemory.WriteByte(0x00, 0xFF);
            cpu.CPUMemory.WriteByte(0x01, 0x00);
            cpu.CPUMemory.WriteByte(0x100, 0x01);

            cpu.Tick();

            //Verify Register Values
            Assert.AreNotEqual(0x00, cpu.A);
            Assert.AreEqual(0x01, cpu.A);

            //Verify Cycles
            Assert.AreEqual(6u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Zero);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Negative);
        }

        [TestMethod]
        [DataRow(0x05, 0x03, true, 0x09, false, false, false, false, DisplayName = "With carry")]
        [DataRow(0xFF, 0x00, true, 0x00, true, true, false, false, DisplayName = "Carry goes past 255")]
        [DataRow(0x7F, 0x00, true, 0x80, false, false, true, true, DisplayName = "127 + carry overflows")]
        [DataRow(0x7F, 0x01, false, 0x80, false, false, true, true, DisplayName = "127 + 1 overflows")]
        [DataRow(0x80, 0xFF, false, 0x7F, true, false, false, true, DisplayName = "-128 + -1 overflows")]
        [DataRow(0x7F, 0xFF, false, 0x7E, true, false, false, false, DisplayName = "127 + -1 doesn't overflow")]
        public void ADC_AddsOperandAndCarry(int a, int operand, bool carryIn, int expected, bool carry, bool zero, bool negative, bool overflow)
        {
            var cpu = new Core(new NROM([0x69, (byte)operand], null)) { A = (byte)a };
            cpu.Status.Carry = carryIn;

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            Assert.AreEqual(carry, cpu.Status.Carry, "Carry");
            Assert.AreEqual(zero, cpu.Status.Zero, "Zero");
            Assert.AreEqual(negative, cpu.Status.Negative, "Negative");
            Assert.AreEqual(overflow, cpu.Status.Overflow, "Overflow");
        }

        [TestMethod]
        public void ADC_EveryCombination()
        {
            var mapper = new RAMCartridge([0x69, 0x00]);
            var cpu = new Core(mapper);

            for (var a = 0; a <= 0xFF; a++)
            {
                for (var operand = 0; operand <= 0xFF; operand++)
                {
                    for (var carry = 0; carry <= 1; carry++)
                    {
                        mapper.WriteByte(0xC001, (byte)operand);
                        cpu.PC = 0xC000;
                        cpu.A = (byte)a;
                        cpu.Status.Carry = carry == 1;

                        cpu.Tick();

                        //A signed result doesn't fit if both values have the same sign, but the result has the other one
                        var result = (byte)(a + operand + carry);
                        var overflow = (a >= 0x80) == (operand >= 0x80) && (result >= 0x80) != (a >= 0x80);

                        if (cpu.A != result || cpu.Status.Carry != a + operand + carry > 0xFF || cpu.Status.Overflow != overflow ||
                            cpu.Status.Zero != (result == 0) || cpu.Status.Negative != result >= 0x80)
                            Assert.Fail($"{a:X2} + {operand:X2} + {carry}: {cpu.A:X2} {cpu.Status}");
                    }
                }
            }
        }
    }
}