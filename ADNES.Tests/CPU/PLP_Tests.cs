using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for PLP Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#PLP
    /// </summary>
    [TestClass]
    public class PLP_Tests
    {
        /// <summary>
        ///     Bits 4 and 5 only exist on the stack, so they're ignored
        /// </summary>
        [TestMethod]
        [DataRow(0b11001111, 0b11101111)]
        [DataRow(0b00110000, 0b00100000)]
        [DataRow(0b10000001, 0b10100001)]
        [DataRow(0b01001010, 0b01101010)]
        public void PLP_PopsFlags(int value, int expected)
        {
            var cpu = new Core(new NROM([0x28], null)) { SP = 0xFC };
            cpu.CPUMemory.WriteByte(0x1FD, (byte)value);

            cpu.Tick();

            Assert.AreEqual((byte)expected, cpu.Status.ToByte());
            Assert.AreEqual(0xFD, cpu.SP);
            Assert.AreEqual(4u, cpu.Cycles);
        }
    }
}
