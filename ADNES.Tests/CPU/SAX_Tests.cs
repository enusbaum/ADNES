using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for SAX Opcode, which is undocumented and stores the accumulator AND X
    ///     https://www.nesdev.org/wiki/Programming_with_unofficial_opcodes
    /// </summary>
    [TestClass]
    public class SAX_Tests
    {
        [TestMethod]
        [DataRow(0x87, 0x0010, DisplayName = "Zero Page")]
        [DataRow(0x97, 0x0015, DisplayName = "Zero Page, Y")]
        [DataRow(0x8F, 0x1210, DisplayName = "Absolute")]
        public void SAX_StoresAccumulatorAndX(int opcode, int expectedAddress)
        {
            var cpu = new Core(new NROM([(byte)opcode, 0x10, 0x12], null)) { A = 0b11001100, X = 0b10101010, Y = 0x05 };
            var flags = cpu.Status.ToByte();

            cpu.Tick();

            Assert.AreEqual(0b10001000, cpu.CPUMemory.ReadByte(expectedAddress));
            Assert.AreEqual(flags, cpu.Status.ToByte());
        }
    }
}
