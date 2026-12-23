using System;
using System.Linq;
using ADNES.APU;
using ADNES.APU.Output;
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
        private const byte DMC = 0x10;
        private const byte FrameIRQ = 0x40;
        private const byte DMCIRQ = 0x80;

        private readonly AudioOutput _output = new(framesPerSecond: 60);
        private readonly Core _apu;

        public Core_Tests()
        {
            _apu = new Core(_output);
        }

        private void Run(int cycles)
        {
            for (var i = 0; i < cycles; i++)
                _apu.Tick();
        }

        /// <summary>
        ///     Runs for a while and returns how loud it was at its loudest, from 0 to 32767
        /// </summary>
        /// <param name="cycles"></param>
        private int ListenFor(int cycles)
        {
            _output.TakeSamples();
            Run(cycles);
            return _output.TakeSamples().Max(sample => Math.Abs((int)sample));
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

        /// <summary>
        ///     The triangle moves twice as often as the pulse channels, but its wave has 4 times as many steps. With the same
        ///     period it therefore plays an octave lower, which is half the pitch.
        /// </summary>
        [TestMethod]
        [DataRow(0x4000, 0xBF, 440, DisplayName = "Pulse 1")]
        [DataRow(0x4004, 0xBF, 440, DisplayName = "Pulse 2")]
        [DataRow(0x4008, 0xFF, 220, DisplayName = "Triangle")]
        public void Note_IsPlayedAtTheRightPitch(int register, int control, int expected)
        {
            _apu.Write(Status, 0x0F);
            _apu.Write(register, (byte)control);
            _apu.Write(register + 2, 253);
            _apu.Write(register + 3, 0x00);
            Run(10_000);
            _output.TakeSamples();

            //One second
            Run((int)(29780.5 * 60));
            var samples = _output.TakeSamples();

            var waves = samples.Zip(samples.Skip(1)).Count(pair => pair.First < 0 && pair.Second >= 0);
            Assert.AreEqual(expected, waves, 1);
        }

        /// <summary>
        ///     The metallic noise repeats 93 steps, so it has a pitch as well: 1,789,773 / (93 * 508) Hz
        /// </summary>
        [TestMethod]
        public void Noise_RepeatsAtTheRightPitch()
        {
            _apu.Write(Status, 0x0F);
            _apu.Write(0x400C, 0x3F);
            _apu.Write(0x400E, 0x80 | 11);
            _apu.Write(0x400F, 0x00);
            Run(10_000);
            _output.TakeSamples();

            Run(93 * 508 * 2);
            var samples = _output.TakeSamples();

            var repeat = samples.Length / 2;
            for (var i = 0; i < repeat; i++)
                Assert.AreEqual(samples[i], samples[repeat + i], 2000);
        }

        /// <summary>
        ///     Games can end a note of the triangle more precisely, since this counter ticks twice as often and has more lengths
        /// </summary>
        [TestMethod]
        public void Triangle_EndsWithLinearCounter()
        {
            _apu.Write(Status, 0x0F);
            _apu.Write(0x4008, 0x04);
            _apu.Write(0x400A, 253);
            _apu.Write(0x400B, 0x01 << 3);

            //It starts at the first quarter frame, which are about 7,500 cycles apart
            Run(8_000);
            Assert.IsTrue(ListenFor(28_000) > 1000);

            Run(5_000);
            Assert.IsTrue(ListenFor(20_000) < 10);
        }

        /// <summary>
        ///     The volume goes down by 1 at every quarter frame, so it takes 16 of them (4 video frames) to fade out completely
        /// </summary>
        [TestMethod]
        [DataRow(0x4000, DisplayName = "Pulse 1")]
        [DataRow(0x4004, DisplayName = "Pulse 2")]
        [DataRow(0x400C, DisplayName = "Noise")]
        public void Volume_FadesOut(int register)
        {
            _apu.Write(Status, 0x0F);
            _apu.Write(register, 0x00);
            _apu.Write(register + 2, 0x80);
            _apu.Write(register + 3, 0x01 << 3);

            //Turning on the console makes a click, which isn't what this is about
            Run(5_000);
            Assert.IsTrue(ListenFor(25_000) > 1000, "Start");

            Run(30_000 * 4);
            Assert.IsTrue(ListenFor(30_000) < 10, "End");
        }

        /// <summary>
        ///     When sliding up, the first channel goes 1 further than the second. Here that takes it to 7, which is too high to be
        ///     played, while the second one stays at 8.
        ///
        ///     https://www.nesdev.org/wiki/APU_Sweep#Calculating_the_target_period
        /// </summary>
        [TestMethod]
        [DataRow(0x4000, false, DisplayName = "Pulse 1")]
        [DataRow(0x4004, true, DisplayName = "Pulse 2")]
        public void Sweep_DiffersBetweenPulseChannels(int register, bool canBeHeard)
        {
            _apu.Write(Status, 0x0F);
            _apu.Write(register, 0xBF);
            _apu.Write(register + 1, 0x89);
            _apu.Write(register + 2, 16);
            _apu.Write(register + 3, 0x00);

            //It slides at every half frame, which is about every 15,000 cycles. This listens before the first and before the
            //second.
            Run(5_000);
            Assert.IsTrue(ListenFor(8_000) > 1000);
            Run(3_000);
            Assert.AreEqual(canBeHeard, ListenFor(10_000) > 1000);
        }

        /// <summary>
        ///     Runs until the DMC needs a byte, which the console would read for it
        /// </summary>
        private void WaitForDMC()
        {
            for (var cycle = 0; !_apu.DMC.NeedsByte; cycle++)
            {
                Assert.IsTrue(cycle < 5_000, "No byte requested");
                Run(1);
            }
        }

        /// <summary>
        ///     Unlike the other channels, it starts by being enabled
        /// </summary>
        [TestMethod]
        public void DMC_IsStartedAndStoppedByStatus()
        {
            _apu.Write(0x4012, 0x01);
            _apu.Write(0x4013, 0x01);
            Assert.AreEqual(0, _apu.ReadStatus());

            _apu.Write(Status, DMC);
            Assert.AreEqual(DMC, _apu.ReadStatus());
            WaitForDMC();
            Assert.AreEqual(0xC040, _apu.DMC.Address);

            _apu.Write(Status, 0x0F);
            Assert.AreEqual(0, _apu.ReadStatus());
        }

        /// <summary>
        ///     Memory can only be read every other cycle, so writing one cycle later makes no difference
        /// </summary>
        [TestMethod]
        [DataRow(1, 2)]
        [DataRow(2, 3)]
        [DataRow(3, 2)]
        public void DMC_RequestsFirstByteWhenMemoryCanBeRead(int cyclesBefore, int expected)
        {
            Run(cyclesBefore);
            _apu.Write(Status, DMC);

            for (var i = 1; i < expected; i++)
                Run(1);
            Assert.IsFalse(_apu.DMC.NeedsByte);

            Run(1);
            Assert.IsTrue(_apu.DMC.NeedsByte);
            Assert.IsTrue(_apu.CanReadMemoryNext);
        }

        /// <summary>
        ///     Reading the status only acknowledges the IRQ of the frame counter, this one takes a write
        /// </summary>
        [TestMethod]
        public void DMC_IRQ_IsAcknowledgedByWritingStatus()
        {
            _apu.Write(FrameCounter, 0x40);
            _apu.Write(0x4010, 0x80);
            _apu.Write(Status, DMC);
            WaitForDMC();
            _apu.DMC.Load(0x00);

            Assert.IsTrue(_apu.IRQ);
            Assert.AreEqual(DMCIRQ, _apu.ReadStatus());
            Assert.AreEqual(DMCIRQ, _apu.ReadStatus());

            _apu.Write(Status, 0x00);
            Assert.IsFalse(_apu.IRQ);
            Assert.AreEqual(0, _apu.ReadStatus());
        }

        /// <summary>
        ///     Some games play samples by writing every level themselves
        /// </summary>
        [TestMethod]
        public void DMC_CanBeHeard()
        {
            //Turning on the console makes a click as well
            Run(100_000);
            Assert.IsTrue(ListenFor(1_000) < 10, "Silence");

            _apu.Write(0x4011, 0x7F);

            Assert.IsTrue(ListenFor(1_000) > 1000, "Click");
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
