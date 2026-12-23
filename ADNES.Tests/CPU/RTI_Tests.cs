using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for RTI Opcode
    ///     http://www.obelisk.me.uk/6502/reference.html#RTI
    /// </summary>
    [TestClass]
    public class RTI_Tests
    {
        [TestMethod]
        public void RTI_PopsFlagsAndProgramCounter()
        {
            var cpu = new Core(new NROM([0x40], null)) { SP = 0xFA };
            cpu.CPUMemory.WriteByte(0x1FB, 0b11001011);
            cpu.CPUMemory.WriteByte(0x1FC, 0x34);
            cpu.CPUMemory.WriteByte(0x1FD, 0x12);

            cpu.Tick();

            //RTS adds 1 to the address, but RTI returns to exactly where the interrupt happened
            Assert.AreEqual(0x1234, cpu.PC);
            Assert.AreEqual(0b11101011, cpu.Status.ToByte());
            Assert.AreEqual(0xFD, cpu.SP);
            Assert.AreEqual(6u, cpu.Cycles);
        }

        [TestMethod]
        public void RTI_ReturnsFromNMI()
        {
            var mapper = new RAMCartridge([0xEA]);
            mapper.WriteByte(0xFFFA, 0x00);
            mapper.WriteByte(0xFFFB, 0x90);
            mapper.WriteByte(0x9000, 0x40);
            var cpu = new Core(mapper) { NMI = true };
            cpu.Status.FromByte(0b11001011);

            //Takes the NMI and executes RTI
            Assert.AreEqual(7 + 6, cpu.Tick());

            Assert.AreEqual(0xC000, cpu.PC);
            Assert.AreEqual(0b11101011, cpu.Status.ToByte());
            Assert.AreEqual(0xFD, cpu.SP);
            Assert.IsFalse(cpu.NMI);
        }

        [TestMethod]
        public void NMI_DisablesInterrupts()
        {
            var mapper = new RAMCartridge([0xEA]);
            mapper.WriteByte(0xFFFA, 0x00);
            mapper.WriteByte(0xFFFB, 0x90);
            mapper.WriteByte(0x9000, 0xEA);
            var cpu = new Core(mapper) { NMI = true };
            cpu.Status.InterruptDisable = false;

            cpu.Tick();

            Assert.AreEqual(0x9001, cpu.PC);
            Assert.IsTrue(cpu.Status.InterruptDisable);
            Assert.AreEqual(0b00100000, cpu.CPUMemory.ReadByte(0x1FB), "Flags on the stack");
        }
    }
}
