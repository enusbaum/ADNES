using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for TAX Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#TAX
    /// </summary>
    [TestClass]
    public class TAX_Tests
    {
        [TestMethod]
        [DataRow(0x42, 0x00, false, false)]
        [DataRow(0x80, 0x00, false, true)]
        [DataRow(0x00, 0x42, true, false)]
        public void TAX_CopiesAToX(int value, int previousValue, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xAA], null)) { A = (byte)value, X = (byte)previousValue };

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.X);
            Assert.AreEqual((byte)value, cpu.A);
            Assert.AreEqual(zero, cpu.Status.Zero);
            Assert.AreEqual(negative, cpu.Status.Negative);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
