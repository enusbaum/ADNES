using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    [TestClass]
    public class BRK_Tests
    {
        [TestMethod]
        public void BRK()
        {
            var mapper = new RAMCartridge([0x00]);
            var cpu = new Core(mapper);
            cpu.CPUMemory.WriteByte(0xFFFE, 0xFE);
            cpu.CPUMemory.WriteByte(0xFFFF, 0xC0);
            cpu.Status.InterruptDisable = false;

            cpu.Tick();

            //Verify Memory Values
            Assert.AreNotEqual(0xC000, cpu.PC);
            Assert.AreEqual(0xC0FE, cpu.PC);

            //Verify Cycles
            Assert.AreEqual(7u, cpu.Cycles);

            //Verify Flags
            Assert.AreEqual(true, cpu.Status.InterruptDisable);
        }

        [TestMethod]
        public void BRK_PushesReturnAddressAndStatus()
        {
            var mapper = new NROM([0x00], null);
            var cpu = new Core(mapper);
            cpu.Status.InterruptDisable = false;
            cpu.Status.Carry = true;

            cpu.Tick();

            //Verify Stack, the return address skips the padding byte that follows BRK
            Assert.AreEqual(0xFA, cpu.SP);
            Assert.AreEqual(0xC0, cpu.CPUMemory.ReadByte(0x01FD));
            Assert.AreEqual(0x02, cpu.CPUMemory.ReadByte(0x01FC));

            //Carry, plus bits 4 (Break) and 5 which are always set by BRK
            Assert.AreEqual(0x31, cpu.CPUMemory.ReadByte(0x01FB));
        }

        [TestMethod]
        public void BRK_RTI_ResumesAfterPaddingByte()
        {
            //BRK, padding, INX, with an RTI at $C010
            var program = new byte[0x11];
            program[0x02] = 0xE8;
            program[0x10] = 0x40;
            var cpu = new Core(new RAMCartridge(program));
            cpu.CPUMemory.WriteByte(0xFFFE, 0x10);
            cpu.CPUMemory.WriteByte(0xFFFF, 0xC0);

            cpu.Tick(3);

            Assert.AreEqual(1, cpu.X);
            Assert.AreEqual(0xC003, cpu.PC);
            Assert.AreEqual(0xFD, cpu.SP);
        }
    }
}