using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the IRQ, which the APU and some cartridges use to interrupt the CPU
    ///     https://www.nesdev.org/wiki/CPU_interrupts
    /// </summary>
    [TestClass]
    public class IRQ_Tests
    {
        private const byte CLI = 0x58;
        private const byte SEI = 0x78;
        private const byte PLP = 0x28;
        private const byte RTI = 0x40;
        private const byte NOP = 0xEA;

        //Where the interrupt handlers are
        private const int IRQHandler = 0x9000;
        private const int NMIHandler = 0xA000;

        /// <summary>
        ///     Creates a CPU with a program at $C000 that's being signaled to interrupt
        /// </summary>
        private static Core CreateCPU(bool interruptDisable, params byte[] program)
        {
            var mapper = new RAMCartridge(program);
            mapper.WriteByte(0xFFFA, NMIHandler & 0xFF);
            mapper.WriteByte(0xFFFB, NMIHandler >> 8);
            mapper.WriteByte(0xFFFE, IRQHandler & 0xFF);
            mapper.WriteByte(0xFFFF, IRQHandler >> 8);
            mapper.WriteByte(IRQHandler, NOP);
            mapper.WriteByte(NMIHandler, NOP);

            var cpu = new Core(mapper);
            cpu.Status.InterruptDisable = interruptDisable;

            //The CPU checks for interrupts at the end of each instruction, so it needs one before it can react
            cpu.CPUMemory.WriteByte(0x0000, NOP);
            cpu.PC = 0x0000;
            cpu.Tick();
            cpu.PC = 0xC000;

            cpu.IRQ = true;
            return cpu;
        }

        [TestMethod]
        public void IRQ_PushesStateAndJumpsToHandler()
        {
            var cpu = CreateCPU(interruptDisable: false, NOP);
            cpu.Status.Carry = true;

            //Includes the first instruction of the handler
            Assert.AreEqual(7 + 2, cpu.Tick());

            Assert.AreEqual(IRQHandler + 1, cpu.PC);
            Assert.IsTrue(cpu.Status.InterruptDisable);
            Assert.AreEqual(0xC0, cpu.CPUMemory.ReadByte(0x1FD));
            Assert.AreEqual(0x00, cpu.CPUMemory.ReadByte(0x1FC));
            Assert.AreEqual(0b00100001, cpu.CPUMemory.ReadByte(0x1FB), "Flags, without the B flag that BRK sets");
        }

        [TestMethod]
        public void IRQ_WhileDisabled_IsIgnored()
        {
            var cpu = CreateCPU(interruptDisable: true, NOP, NOP);

            cpu.Tick(2);

            Assert.AreEqual(0xC002, cpu.PC);
        }

        /// <summary>
        ///     Unlike an NMI, an IRQ stays until the handler deals with whatever caused it
        /// </summary>
        [TestMethod]
        public void IRQ_StillSignaledAfterHandler_InterruptsAgain()
        {
            var cpu = CreateCPU(interruptDisable: false, NOP);
            cpu.CPUMemory.WriteByte(IRQHandler, RTI);

            Assert.AreEqual(7 + 6, cpu.Tick());
            Assert.AreEqual(0xC000, cpu.PC);

            Assert.AreEqual(7 + 6, cpu.Tick());
            Assert.AreEqual(0xC000, cpu.PC);
        }

        [TestMethod]
        public void IRQ_NoLongerSignaled_DoesNotInterrupt()
        {
            var cpu = CreateCPU(interruptDisable: false, NOP);
            cpu.IRQ = false;

            cpu.Tick();

            Assert.AreEqual(0xC001, cpu.PC);
        }

        /// <summary>
        ///     CLI and PLP change the flag after the CPU has checked for interrupts, so one more instruction runs first
        /// </summary>
        [TestMethod]
        [DataRow(CLI)]
        [DataRow(PLP)]
        public void IRQ_EnabledByCLIOrPLP_IsTakenAfterNextInstruction(int opcode)
        {
            var cpu = CreateCPU(interruptDisable: true, (byte)opcode, NOP, NOP);

            cpu.Tick();
            Assert.AreEqual(0xC001, cpu.PC);

            cpu.Tick();
            Assert.AreEqual(0xC002, cpu.PC);

            cpu.Tick();
            Assert.AreEqual(IRQHandler + 1, cpu.PC);
        }

        /// <summary>
        ///     For the same reason, an IRQ can still be taken right after SEI. The flag it set does end up on the stack.
        /// </summary>
        [TestMethod]
        public void IRQ_DisabledBySEI_IsStillTaken()
        {
            var cpu = CreateCPU(interruptDisable: false, SEI);
            cpu.IRQ = false;
            cpu.Tick();
            cpu.IRQ = true;

            cpu.Tick();

            Assert.AreEqual(IRQHandler + 1, cpu.PC);
            Assert.AreEqual(0b00100100, cpu.CPUMemory.ReadByte(0x1FB));
        }

        /// <summary>
        ///     RTI restores the flag early enough
        /// </summary>
        [TestMethod]
        public void IRQ_EnabledByRTI_IsTakenRightAway()
        {
            var cpu = CreateCPU(interruptDisable: true, RTI);
            cpu.SP = 0xFA;
            cpu.CPUMemory.WriteByte(0x1FB, 0x00);
            cpu.CPUMemory.WriteByte(0x1FC, 0x34);
            cpu.CPUMemory.WriteByte(0x1FD, 0x12);

            cpu.Tick();
            Assert.AreEqual(0x1234, cpu.PC);

            cpu.Tick();
            Assert.AreEqual(IRQHandler + 1, cpu.PC);
        }

        [TestMethod]
        public void IRQ_AlongWithNMI_WaitsForNMI()
        {
            var cpu = CreateCPU(interruptDisable: false, NOP);
            cpu.NMI = true;

            cpu.Tick();

            Assert.AreEqual(NMIHandler + 1, cpu.PC);
        }
    }
}
