using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for SEC Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#SEC
    /// </summary>
    [TestClass]
    public class SEC_Tests
    {
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SEC_SetsCarry(bool previousValue)
        {
            var cpu = new Core(new NROM([0x38], null));
            cpu.Status.Carry = previousValue;

            cpu.Tick();

            Assert.IsTrue(cpu.Status.Carry);
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
