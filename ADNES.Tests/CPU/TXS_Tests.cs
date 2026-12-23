using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for TXS Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#TXS
    /// </summary>
    [TestClass]
    public class TXS_Tests
    {
        /// <summary>
        ///     Unlike the other transfers, this one doesn't affect the flags
        /// </summary>
        [TestMethod]
        [DataRow(0x42)]
        [DataRow(0x80)]
        [DataRow(0x00)]
        public void TXS_CopiesXToStackPointer(int value)
        {
            var cpu = new Core(new NROM([0x9A], null)) { X = (byte)value };
            var flags = cpu.Status.ToByte();

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.SP);
            Assert.AreEqual(flags, cpu.Status.ToByte());
            Assert.AreEqual(2u, cpu.Cycles);
        }
    }
}
