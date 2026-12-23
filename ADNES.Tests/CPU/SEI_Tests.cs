using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for SEI Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#SEI
    /// </summary>
    [TestClass]
    public class SEI_Tests
    {
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SEI_SetsInterruptDisable(bool previousValue)
        {
            var cpu = new Core(new NROM([0x78], null));
            cpu.Status.InterruptDisable = previousValue;

            cpu.Tick();

            Assert.IsTrue(cpu.Status.InterruptDisable);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
