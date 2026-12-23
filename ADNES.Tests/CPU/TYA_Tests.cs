using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for TYA Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#TYA
    /// </summary>
    [TestClass]
    public class TYA_Tests
    {
        [TestMethod]
        [DataRow(0x42, 0x00, false, false)]
        [DataRow(0x80, 0x00, false, true)]
        [DataRow(0x00, 0x42, true, false)]
        public void TYA_CopiesYToA(int value, int previousValue, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0x98], null)) { Y = (byte)value, A = (byte)previousValue };

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.A);
            Assert.AreEqual((byte)value, cpu.Y);
            Assert.AreEqual(zero, cpu.Status.Zero);
            Assert.AreEqual(negative, cpu.Status.Negative);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
