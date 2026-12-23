using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for TSX Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#TSX
    /// </summary>
    [TestClass]
    public class TSX_Tests
    {
        [TestMethod]
        [DataRow(0x42, 0x00, false, false)]
        [DataRow(0x80, 0x00, false, true)]
        [DataRow(0x00, 0x42, true, false)]
        public void TSX_CopiesSPToX(int value, int previousValue, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xBA], null)) { SP = (byte)value, X = (byte)previousValue };

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.X);
            Assert.AreEqual((byte)value, cpu.SP);
            Assert.AreEqual(zero, cpu.Status.Zero);
            Assert.AreEqual(negative, cpu.Status.Negative);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
