using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    [TestClass]
    public class PLA_Tests
    {
        [TestMethod]
        public void PLA_Implied()
        {
            //Test Program
            // PHA -- Pushes value of 1 to stack
            // LDA 0x00 -- Loads 0x00 into the accumulator
            // PLA -- Pops the value of 1 from stack to accumulator
            var mapper = new NROM([0x48, 0xA9, 0x00, 0x68], null);
            var cpu = new Core(mapper) { A = 0x01 };

            var test = new byte[] { };

            cpu.Tick(3);

            //Verify Registers
            //Not Modified

            //Verify Cycles
            Assert.AreEqual(9u, cpu.Cycles);

            //Verify Flags
            //Not Modified

            //Verify Stack
            Assert.AreEqual(0x01, cpu.A);
        }

        [TestMethod]
        [DataRow(0x42, false, false)]
        [DataRow(0x80, false, true)]
        [DataRow(0x00, true, false)]
        public void PLA_SetsFlags(int value, bool zero, bool negative)
        {
            var cpu = new Core(new NROM([0x68], null)) { A = 0x55, SP = 0xFC };
            cpu.CPUMemory.WriteByte(0x1FD, (byte)value);

            cpu.Tick();

            Assert.AreEqual((byte)value, cpu.A);
            Assert.AreEqual(0xFD, cpu.SP);
            Assert.AreEqual(zero, cpu.Status.Zero);
            Assert.AreEqual(negative, cpu.Status.Negative);
        }
    }
}
