using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for LAX Opcode, which is undocumented and does an LDA and LDX at once
    ///     https://www.nesdev.org/wiki/Programming_with_unofficial_opcodes
    /// </summary>
    [TestClass]
    public class LAX_Tests
    {
        [TestMethod]
        [DataRow(0x42, false, false)]
        [DataRow(0x80, false, true)]
        [DataRow(0x00, true, false)]
        public void LAX_LoadsAccumulatorAndX(int value, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0xA7, 0x10], null)) { A = 0x55, X = 0xAA };
            cpu.CPUMemory.WriteByte(0x10, (byte)value);

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.A);
            Assert.AreEqual((byte)value, cpu.X);
            Assert.AreEqual(zero, cpu.Status.Zero);
            Assert.AreEqual(negative, cpu.Status.Negative);
        }
    }
}
