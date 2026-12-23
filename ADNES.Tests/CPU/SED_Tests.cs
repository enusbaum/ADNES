using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for SED Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#SED
    /// </summary>
    [TestClass]
    public class SED_Tests
    {
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SED_SetsDecimalMode(bool previousValue)
        {
            var cpu = new Core(new NROM([0xF8], null));
            cpu.Status.DecimalMode = previousValue;

            cpu.Tick();

            Assert.IsTrue(cpu.Status.DecimalMode);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
