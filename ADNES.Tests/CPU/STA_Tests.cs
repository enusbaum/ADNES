using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for STA Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#STA
    /// </summary>
    [TestClass]
    public class STA_Tests
    {
        [TestMethod]
        [DataRow(0x85, 0x0010, 3, DisplayName = "Zero Page")]
        [DataRow(0x95, 0x0015, 4, DisplayName = "Zero Page, X")]
        [DataRow(0x8D, 0x1210, 4, DisplayName = "Absolute")]
        public void STA_StoresA(int opcode, int expectedAddress, int expectedCycles)
        {
            var cpu = new Core(new NROM([(byte)opcode, 0x10, 0x12], null)) { X = 0x05, A = 0x42 };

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
        public void STA_DoesNotChangeFlags(int value)
        {
            var cpu = new Core(new NROM([0x85, 0x10], null)) { A = (byte)value };
            var flags = cpu.Status.ToByte();

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.CPUMemory.ReadByte(0x10));
            Assert.AreEqual(flags, cpu.Status.ToByte());
        }

        [TestMethod]
        [DataRow(0x9D, DisplayName = "Absolute, X")]
        [DataRow(0x99, DisplayName = "Absolute, Y")]
        public void STA_AbsoluteIndexed(int opcode)
        {
            var cpu = new Core(new NROM([(byte)opcode, 0x34, 0x12], null)) { A = 0x42, X = 0x05, Y = 0x05 };

            cpu.Tick();

            Assert.AreEqual(0x42, cpu.CPUMemory.ReadByte(0x1239));
            Assert.AreEqual(5u, cpu.Cycles);
        }

        [TestMethod]
        public void STA_IndexedIndirect()
        {
            var cpu = new Core(new NROM([0x81, 0x10], null)) { A = 0x42, X = 0x05 };
            cpu.CPUMemory.WriteByte(0x15, 0x34);
            cpu.CPUMemory.WriteByte(0x16, 0x12);

            cpu.Tick();

            Assert.AreEqual(0x42, cpu.CPUMemory.ReadByte(0x1234));
            Assert.AreEqual(6u, cpu.Cycles);
        }

        [TestMethod]
        public void STA_IndirectIndexed()
        {
            var cpu = new Core(new NROM([0x91, 0x10], null)) { A = 0x42, Y = 0x05 };
            cpu.CPUMemory.WriteByte(0x10, 0x34);
            cpu.CPUMemory.WriteByte(0x11, 0x12);

            cpu.Tick();

            Assert.AreEqual(0x42, cpu.CPUMemory.ReadByte(0x1239));
            Assert.AreEqual(6u, cpu.Cycles);
        }
    }
}
