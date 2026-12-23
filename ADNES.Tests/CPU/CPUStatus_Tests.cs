using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the CPU status flags, and how they're pushed to and pulled from the stack
    ///     https://www.nesdev.org/wiki/Status_flags
    /// </summary>
    [TestClass]
    public class CPUStatus_Tests
    {
        private const byte Unused = 0x20;
        private const byte BFlag = 0x10;

        [TestMethod]
        [DataRow(0x01, nameof(CPUStatus.Carry))]
        [DataRow(0x02, nameof(CPUStatus.Zero))]
        [DataRow(0x04, nameof(CPUStatus.InterruptDisable))]
        [DataRow(0x08, nameof(CPUStatus.DecimalMode))]
        [DataRow(0x40, nameof(CPUStatus.Overflow))]
        [DataRow(0x80, nameof(CPUStatus.Negative))]
        public void EachFlag_HasItsOwnBit(int bit, string flag)
        {
            var property = typeof(CPUStatus).GetProperty(flag);
            var status = new CPUStatus();

            //Only this flag is set
            status.FromByte((byte)bit);
            Assert.AreEqual(true, property.GetValue(status));
            Assert.AreEqual((byte)(bit | Unused), status.ToByte());

            //Every other flag is set
            status.FromByte((byte)~bit);
            Assert.AreEqual(false, property.GetValue(status));
            Assert.AreEqual((byte)(~bit & ~BFlag), status.ToByte());
        }

        /// <summary>
        ///     The B flag isn't a flag the CPU can hold, it only exists in the byte that's pushed to the stack: set by PHP and
        ///     BRK, and clear by an interrupt
        /// </summary>
        [TestMethod]
        [DataRow(0x28, DisplayName = "PLP")]
        [DataRow(0x40, DisplayName = "RTI")]
        public void PulledBFlag_IsNotPushedByNextNMI(int opcode)
        {
            var cpu = new Core(new NROM([(byte)opcode], null)) { SP = 0xF0 };
            cpu.CPUMemory.WriteByte(0x01F1, 0xFF);

            cpu.Tick();
            cpu.NMI = true;
            var stackPointer = cpu.SP;
            cpu.Tick();

            //The status is the third byte pushed, after the return address
            Assert.AreEqual((byte)0xEF, cpu.CPUMemory.ReadByte(0x0100 + stackPointer - 2));
        }

        /// <summary>
        ///     Flags that are set are in upper case
        /// </summary>
        [TestMethod]
        [DataRow(0b11001111, "NODIZC")]
        [DataRow(0b00000000, "nodizc")]
        [DataRow(0b10000001, "NodizC")]
        [DataRow(0b01001010, "nODiZc")]
        [DataRow(0b00000100, "nodIzc")]
        public void ToString_ShowsFlags(int value, string expected)
        {
            var status = new CPUStatus();

            status.FromByte((byte)value);

            Assert.AreEqual(expected, status.ToString());
        }
    }
}
