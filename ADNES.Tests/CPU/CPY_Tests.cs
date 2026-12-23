using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    [TestClass]
    public class CPY_Tests
    {
        [TestMethod]
        public void CPY_Immediate_Carry()
        {
            var mapper = new NROM([0xC0, 0x7E], null);
            var cpu = new Core(mapper) { Y = 0x7F };

            cpu.Tick();

            //Verify Cycles
            Assert.AreEqual(2u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Negative);
            Assert.AreEqual(true, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Zero);
        }

        [TestMethod]
        public void CPY_Immediate_Carry_Zero()
        {
            var mapper = new NROM([0xC0, 0x7F], null);
            var cpu = new Core(mapper) { Y = 0x7F };

            cpu.Tick();

            //Verify Cycles
            Assert.AreEqual(2u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Negative);
            Assert.AreEqual(true, cpu.Status.Carry);
            Assert.AreEqual(true, cpu.Status.Zero);
        }

        [TestMethod]
        public void CPY_Immediate_Negative()
        {
            var mapper = new NROM([0xC0, 0x01], null);
            var cpu = new Core(mapper) { Y = 0x00 };

            cpu.Tick();

            //Verify Cycles
            Assert.AreEqual(2u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(true, cpu.Status.Negative);
            Assert.AreEqual(false, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Zero);
        }

        [TestMethod]
        public void CPY_ZeroPage_Carry()
        {
            var mapper = new NROM([0xC4, 0x00], null);
            var cpu = new Core(mapper) { Y = 0x7F };
            cpu.CPUMemory.WriteByte(0x00, 0x7E);

            cpu.Tick();

            //Verify Cycles
            Assert.AreEqual(3u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Negative);
            Assert.AreEqual(true, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Zero);
        }

        [TestMethod]
        public void CPY_Absolute_Carry()
        {
            var mapper = new NROM([0xCC, 0x03, 0xC0, 0x7E], null);
            var cpu = new Core(mapper) { Y = 0x7F };

            cpu.Tick();

            //Verify Cycles
            Assert.AreEqual(4u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(false, cpu.Status.Negative);
            Assert.AreEqual(true, cpu.Status.Carry);
            Assert.AreEqual(false, cpu.Status.Zero);
        }

        /// <summary>
        ///     The operand is an address, so it can't be compared to directly
        /// </summary>
        [TestMethod]
        [DataRow((byte)0xC4, DisplayName = "Zero Page")]
        [DataRow((byte)0xCC, DisplayName = "Absolute")]
        public void CPY_ComparesToMemory(byte opcode)
        {
            var cpu = new Core(new NROM([opcode, 0x10, 0x00], null)) { Y = 0x42 };
            cpu.CPUMemory.WriteByte(0x10, 0x42);

            cpu.Tick();

            Assert.IsTrue(cpu.Status.Zero);
            Assert.IsTrue(cpu.Status.Carry);
            Assert.IsFalse(cpu.Status.Negative);
        }
    }
}