using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the less common undocumented opcodes: the immediate ones that combine two operations, and the
    ///     unstable ones
    ///     https://www.nesdev.org/wiki/Programming_with_unofficial_opcodes
    ///     https://www.nesdev.org/wiki/CPU_unofficial_opcodes
    /// </summary>
    [TestClass]
    public class UndocumentedOpcodes_Tests
    {
        private static void AssertFlags(Core cpu, bool carry, bool zero, bool negative)
        {
            Assert.AreEqual(carry, cpu.Status.Carry, "Carry");
            Assert.AreEqual(zero, cpu.Status.Zero, "Zero");
            Assert.AreEqual(negative, cpu.Status.Negative, "Negative");
        }

        [TestMethod]
        [DataRow(0x0B, 0xF0, 0x8F, 0x80, true, false, true)]
        [DataRow(0x0B, 0x7F, 0x41, 0x41, false, false, false)]
        [DataRow(0x0B, 0x0F, 0xF0, 0x00, false, true, false)]
        [DataRow(0x2B, 0xF0, 0x8F, 0x80, true, false, true)]
        [DataRow(0x2B, 0x0F, 0xF0, 0x00, false, true, false)]
        public void ANC_AndsAccumulatorAndCopiesNegativeToCarry(int opcode, int a, int operand, int expected, bool carry, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([(byte)opcode, (byte)operand], null)) { A = (byte)a };
            cpu.Status.Carry = !carry;

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            AssertFlags(cpu, carry, zero, negative);
        }

        [TestMethod]
        [DataRow(0xFF, 0x03, 0x01, true, false)]
        [DataRow(0xFE, 0xFE, 0x7F, false, false)]
        [DataRow(0x01, 0xFF, 0x00, true, true)]
        [DataRow(0x0F, 0xF0, 0x00, false, true)]
        public void ALR_AndsAccumulatorThenShiftsRight(int a, int operand, int expected, bool carry, bool zero)
        {
            var cpu = new Core(new NROM([0x4B, (byte)operand], null)) { A = (byte)a };
            cpu.Status.Carry = !carry;

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            AssertFlags(cpu, carry, zero, false);
        }

        [TestMethod]
        [DataRow(0xFF, 0xFF, true, 0xFF, true, false, false, true, DisplayName = "Bits 6 and 5 set")]
        [DataRow(0x80, 0xFF, false, 0x40, true, true, false, false, DisplayName = "Only bit 6 set")]
        [DataRow(0x40, 0xFF, false, 0x20, false, true, false, false, DisplayName = "Only bit 5 set")]
        [DataRow(0x01, 0x01, false, 0x00, false, false, true, false, DisplayName = "Bit 0 doesn't go to Carry")]
        [DataRow(0xFF, 0x00, true, 0x80, false, false, false, true, DisplayName = "Carry goes to bit 7")]
        public void ARR_AndsAccumulatorThenRotatesRight(int a, int operand, bool carryIn, int expected, bool carry, bool overflow, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0x6B, (byte)operand], null)) { A = (byte)a };
            cpu.Status.Carry = carryIn;

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            Assert.AreEqual(overflow, cpu.Status.Overflow, "Overflow");
            AssertFlags(cpu, carry, zero, negative);
        }

        [TestMethod]
        [DataRow(0xF5, 0x8F, 0x85, false, true)]
        [DataRow(0x0F, 0xF0, 0x00, true, false)]
        public void XAA_StoresXAndOperandInAccumulator(int x, int operand, int expected, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0x8B, (byte)operand], null)) { A = 0x00, X = (byte)x };

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            Assert.AreEqual((byte)x, cpu.X);
            AssertFlags(cpu, false, zero, negative);
        }

        [TestMethod]
        [DataRow(0x85, false, true)]
        [DataRow(0x00, true, false)]
        public void LXA_LoadsAccumulatorAndX(int operand, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xAB, (byte)operand], null)) { A = 0x12, X = 0x34 };

            cpu.Tick();

            Assert.AreEqual((byte)operand, cpu.A);
            Assert.AreEqual((byte)operand, cpu.X);
            AssertFlags(cpu, false, zero, negative);
        }

        [TestMethod]
        [DataRow(0x10, 0x20, true, false, false)]
        [DataRow(0x30, 0x00, true, true, false)]
        [DataRow(0x31, 0xFF, false, false, true)]
        public void AXS_SubtractsOperandFromAccumulatorAndX(int operand, int expected, bool carry, bool zero, bool negative)
        {
            //A & X is $30. The carry going in has no effect, unlike SBC
            var cpu = new Core(new NROM([0xCB, (byte)operand], null)) { A = 0xF0, X = 0x3C };
            cpu.Status.Carry = !carry;

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.X);
            Assert.AreEqual((byte)0xF0, cpu.A);
            AssertFlags(cpu, carry, zero, negative);
        }

        [TestMethod]
        [DataRow(0xF3, 0x7D, 0x71, false, false)]
        [DataRow(0xF3, 0xFD, 0xF1, false, true)]
        [DataRow(0x02, 0xFD, 0x00, true, false)]
        public void LAS_LoadsMemoryAndStackPointer(int memory, int sp, int expected, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xBB, 0x00, 0x03], null)) { Y = 0x05, SP = (byte)sp };
            cpu.CPUMemory.WriteByte(0x0305, (byte)memory);

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.A);
            Assert.AreEqual((byte)expected, cpu.X);
            Assert.AreEqual((byte)expected, cpu.SP);
            AssertFlags(cpu, false, zero, negative);
        }

        /// <summary>
        ///     SHA, SHX, SHY and TAS store a register ANDed with the high byte of the address (before indexing) + 1
        ///
        ///     The program for each stores to $06xx, so the register is ANDed with 7
        /// </summary>
        private static Core HighByteStore(int opcode, byte low, byte index)
        {
            var indirect = opcode == 0x93;
            var cpu = new Core(new NROM([(byte)opcode, indirect ? (byte)0x10 : low, 0x06], null)) { A = 0xF7, X = 0xFD, Y = 0xF5, SP = 0xFF };
            cpu.CPUMemory.WriteByte(0x0010, low);
            cpu.CPUMemory.WriteByte(0x0011, 0x06);

            //SHY is indexed by X, the others by Y
            if (opcode == 0x9C)
                cpu.X = index;
            else
                cpu.Y = index;

            return cpu;
        }

        [TestMethod]
        [DataRow(0x93, DisplayName = "SHA (Indirect),Y")]
        [DataRow(0x9F, DisplayName = "SHA Absolute,Y")]
        [DataRow(0x9E, DisplayName = "SHX Absolute,Y")]
        [DataRow(0x9C, DisplayName = "SHY Absolute,X")]
        [DataRow(0x9B, DisplayName = "TAS Absolute,Y")]
        public void HighByteStore_WithinPage_StoresRegisterAndHighByte(int opcode)
        {
            var cpu = HighByteStore(opcode, 0x10, 0x05);

            cpu.Tick();

            Assert.AreEqual((byte)0x05, cpu.CPUMemory.ReadByte(0x0615));
        }

        [TestMethod]
        [DataRow(0x93, DisplayName = "SHA (Indirect),Y")]
        [DataRow(0x9F, DisplayName = "SHA Absolute,Y")]
        [DataRow(0x9E, DisplayName = "SHX Absolute,Y")]
        [DataRow(0x9C, DisplayName = "SHY Absolute,X")]
        [DataRow(0x9B, DisplayName = "TAS Absolute,Y")]
        public void HighByteStore_CrossingPage_ReplacesHighByteOfAddressWithValue(int opcode)
        {
            //$06F0 + $20 is $0710, but the value stored ($05) ends up as the high byte of the address
            var cpu = HighByteStore(opcode, 0xF0, 0x20);

            cpu.Tick();

            Assert.AreEqual((byte)0x05, cpu.CPUMemory.ReadByte(0x0510));
            Assert.AreEqual((byte)0x00, cpu.CPUMemory.ReadByte(0x0710));
        }

        [TestMethod]
        public void SHA_PointerAtEndOfZeroPage_WrapsToItsStart()
        {
            var cpu = new Core(new NROM([0x93, 0xFF], null)) { A = 0x05, X = 0xFF, Y = 0x05 };
            cpu.CPUMemory.WriteByte(0x00FF, 0x10);
            cpu.CPUMemory.WriteByte(0x0000, 0x06);
            cpu.CPUMemory.WriteByte(0x0100, 0x03);

            cpu.Tick();

            Assert.AreEqual((byte)0x05, cpu.CPUMemory.ReadByte(0x0615));
        }

        [TestMethod]
        public void TAS_SetsStackPointerToAccumulatorAndX()
        {
            var cpu = HighByteStore(0x9B, 0x10, 0x05);

            cpu.Tick();

            Assert.AreEqual((byte)(0xF7 & 0xFD), cpu.SP);
            Assert.AreEqual((byte)0xF7, cpu.A);
            Assert.AreEqual((byte)0xFD, cpu.X);
        }
    }
}
