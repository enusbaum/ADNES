using ADNES.APU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the APU registers
    ///     https://www.nesdev.org/wiki/APU_registers
    /// </summary>
    [TestClass]
    public class Core_Tests
    {
        private const int Status = 0x4015;
        private const int FrameCounter = 0x4017;

        //Status bits
        private const byte Pulse1 = 0x01;
        private const byte Pulse2 = 0x02;
        private const byte Triangle = 0x04;
        private const byte Noise = 0x08;
        private const byte FrameIRQ = 0x40;

        private readonly Core _apu = new();

        private void Run(int cycles)
        {
            for (var i = 0; i < cycles; i++)
                _apu.Tick();
        }

        /// <summary>
        ///     The last register of each channel starts a note
        /// </summary>
        [TestMethod]
        [DataRow(0x4003, Pulse1)]
        [DataRow(0x4007, Pulse2)]
        [DataRow(0x400B, Triangle)]
        [DataRow(0x400F, Noise)]
        public void Status_ShowsWhichChannelsArePlaying(int register, int expected)
        {
            _apu.Write(Status, 0x0F);
            Assert.AreEqual(0, _apu.ReadStatus());

            _apu.Write(register, 0x00);

            Assert.AreEqual((byte)expected, _apu.ReadStatus());
        }

        [TestMethod]
        [DataRow(0x4003, Pulse1)]
        [DataRow(0x4007, Pulse2)]
        [DataRow(0x400B, Triangle)]
        [DataRow(0x400F, Noise)]
        public void Status_EnablesChannels(int register, int channel)
        {
            //Every channel but this one is enabled
            _apu.Write(Status, (byte)(0x0F & ~channel));
            _apu.Write(register, 0x00);
            Assert.AreEqual(0, _apu.ReadStatus());

            _apu.Write(Status, (byte)channel);
            _apu.Write(register, 0x00);
            Assert.AreEqual((byte)channel, _apu.ReadStatus());
        }

        /// <summary>
        ///     Every channel has a bit that lets a note play forever, but the triangle's is in a different place
        /// </summary>
        [TestMethod]
        [DataRow(0x4000, 0x20, Pulse1)]
        [DataRow(0x4004, 0x20, Pulse2)]
        [DataRow(0x4008, 0x80, Triangle)]
        [DataRow(0x400C, 0x20, Noise)]
        public void Note_EndsUnlessHalted(int register, int haltBit, int channel)
        {
            _apu.Write(FrameCounter, 0x40);
            _apu.Write(Status, 0x0F);
            _apu.Write(register, (byte)haltBit);

            //The shortest note, which lasts 2 half frames
            for (var startRegister = 0x4003; startRegister <= 0x400F; startRegister += 4)
                _apu.Write(startRegister, 0x03 << 3);

            Run(15_000);
            Assert.AreEqual(0x0F, _apu.ReadStatus());

            Run(15_000);
            Assert.AreEqual((byte)channel, _apu.ReadStatus());
        }

        [TestMethod]
        public void Status_ReadingAcknowledgesFrameIRQ()
        {
            Run(30_000);
            Assert.IsTrue(_apu.IRQ);

            Assert.AreEqual(FrameIRQ, _apu.ReadStatus());

            Assert.IsFalse(_apu.IRQ);
            Assert.AreEqual(0, _apu.ReadStatus());
        }

        [TestMethod]
        public void FrameCounter_CanDisableIRQ()
        {
            _apu.Write(FrameCounter, 0x40);

            Run(100_000);

            Assert.IsFalse(_apu.IRQ);
        }
    }
}
