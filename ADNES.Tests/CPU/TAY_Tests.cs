using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for TAY Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#TAY
    /// </summary>
    [TestClass]
    public class TAY_Tests
    {
        [TestMethod]
        [DataRow(0x42, 0x00, false, false)]
        [DataRow(0x80, 0x00, false, true)]
        [DataRow(0x00, 0x42, true, false)]
        public void TAY_CopiesAToY(int value, int previousValue, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xA8], null)) { A = (byte)value, Y = (byte)previousValue };

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.Y);
            Assert.AreEqual((byte)value, cpu.A);
            Assert.AreEqual(zero, cpu.Status.Zero);
            Assert.AreEqual(negative, cpu.Status.Negative);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
