using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for STY Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#STY
    /// </summary>
    [TestClass]
    public class STY_Tests
    {
        [TestMethod]
        [DataRow(0x84, 0x0010, 3, DisplayName = "Zero Page")]
        [DataRow(0x94, 0x0015, 4, DisplayName = "Zero Page, X")]
        [DataRow(0x8C, 0x1210, 4, DisplayName = "Absolute")]
        public void STY_StoresY(int opcode, int expectedAddress, int expectedCycles)
        {
            var cpu = new Core(new NROM([(byte)opcode, 0x10, 0x12], null)) { X = 0x05, Y = 0x42 };

            cpu.Tick();

            Assert.AreEqual(0x42, cpu.CPUMemory.ReadByte(expectedAddress));
            Assert.AreEqual(expectedCycles, cpu.Cycles);
        }

        /// <summary>
        ///     Only instructions that load or change a value affect the flags
        /// </summary>
        [TestMethod]
        [DataRow(0x00)]
        [DataRow(0x80)]
        public void STY_DoesNotChangeFlags(int value)
        {
            var cpu = new Core(new NROM([0x84, 0x10], null)) { Y = (byte)value };
            var flags = cpu.Status.ToByte();

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.CPUMemory.ReadByte(0x10));
            Assert.AreEqual(flags, cpu.Status.ToByte());
        }
    }
}
