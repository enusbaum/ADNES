using System.Collections.Generic;
using System.Linq;
using ADNES.APU.Channels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the delta modulation channel, which plays recorded samples
    ///     https://www.nesdev.org/wiki/APU_DMC
    /// </summary>
    [TestClass]
    public class DMC_Tests
    {
        //The first register
        private const byte EnableIRQ = 0x80;
        private const byte Loop = 0x40;
        private const byte Fastest = 0x0F;

        /// <summary>
        ///     CPU cycles that a byte takes at the fastest rate
        /// </summary>
        private const int CyclesPerByte = 54 * 8;

        private readonly DMC _dmc = new();

        /// <summary>
        ///     Address of every byte that the channel has requested so far
        /// </summary>
        private readonly List<int> _addresses = [];

        /// <summary>
        ///     Advances the channel, and hands it the bytes that it requests right away
        /// </summary>
        /// <param name="cycles"></param>
        /// <param name="sample">Value of every byte</param>
        /// <returns>Output after each cycle</returns>
        private int[] Run(int cycles, byte sample = 0x00) =>
            Enumerable.Range(0, cycles).Select(_ =>
            {
                _dmc.Tick();
                if (_dmc.NeedsByte)
                {
                    _addresses.Add(_dmc.Address);
                    _dmc.Load(sample);
                }

                return _dmc.Output;
            }).ToArray();

        /// <summary>
        ///     Starts a sample
        /// </summary>
        /// <param name="control">First register: rate, loop and IRQ</param>
        /// <param name="address">Third register</param>
        /// <param name="length">Fourth register</param>
        private void Start(byte control = Fastest, byte address = 0, byte length = 0)
        {
            _dmc.Write(0, control);

            //The rate changes after the current step, which takes the longest when the console is turned on
            Run(428);

            _dmc.Write(2, address);
            _dmc.Write(3, length);
            _dmc.Start(isOddCycle: false);
        }

        /// <summary>
        ///     Every value that the output had, without those that it kept
        /// </summary>
        private static int[] Changes(IEnumerable<int> output) =>
            output.Aggregate(new List<int>(), (changes, level) =>
            {
                if (changes.Count == 0 || changes[^1] != level) changes.Add(level);
                return changes;
            }).ToArray();

        /// <summary>
        ///     Games can also set the output themselves, which is how some play samples without the rest of the channel
        /// </summary>
        [TestMethod]
        [DataRow(0x00, 0)]
        [DataRow(0x40, 64)]
        [DataRow(0x7F, 127)]
        [DataRow(0xFF, 127, DisplayName = "The highest bit isn't connected")]
        public void Output_CanBeSet(int value, int expected)
        {
            _dmc.Write(1, (byte)value);

            Assert.AreEqual(expected, _dmc.Output);
        }

        /// <summary>
        ///     Each bit is a step up or down, starting with the lowest one
        /// </summary>
        [TestMethod]
        public void Output_FollowsBitsOfSample()
        {
            _dmc.Write(1, 64);
            Start();

            var output = Run(CyclesPerByte * 3, sample: 0b0011_0111);

            CollectionAssert.AreEqual(new[] { 64, 66, 68, 70, 68, 70, 72, 70, 68 }, Changes(output));
        }

        /// <summary>
        ///     A step that would leave the range is skipped, instead of being cut short
        /// </summary>
        [TestMethod]
        [DataRow(3, 0x00, 1)]
        [DataRow(2, 0x00, 0)]
        [DataRow(124, 0xFF, 126)]
        [DataRow(125, 0xFF, 127)]
        public void Output_StaysInRange(int start, int sample, int expected)
        {
            _dmc.Write(1, (byte)start);
            Start();

            var output = Run(CyclesPerByte * 3, (byte)sample);

            CollectionAssert.AreEqual(new[] { start, expected }, Changes(output));
        }

        [TestMethod]
        [DataRow(0x0, 428)]
        [DataRow(0x1, 380)]
        [DataRow(0x2, 340)]
        [DataRow(0x3, 320)]
        [DataRow(0x4, 286)]
        [DataRow(0x5, 254)]
        [DataRow(0x6, 226)]
        [DataRow(0x7, 214)]
        [DataRow(0x8, 190)]
        [DataRow(0x9, 160)]
        [DataRow(0xA, 142)]
        [DataRow(0xB, 128)]
        [DataRow(0xC, 106)]
        [DataRow(0xD, 84)]
        [DataRow(0xE, 72)]
        [DataRow(0xF, 54)]
        public void Rate_IsCyclesBetweenSteps(int rate, int expected)
        {
            Start((byte)rate);

            //Alternates between up and down, so that every bit changes the output
            var output = Run(expected * 8 * 3 + 428, sample: 0b0101_0101);

            var changes = Enumerable.Range(1, output.Length - 1).Where(cycle => output[cycle] != output[cycle - 1]).ToArray();
            Assert.AreEqual(8, changes.Length);
            for (var i = 1; i < changes.Length; i++)
                Assert.AreEqual(expected, changes[i] - changes[i - 1]);
        }

        [TestMethod]
        [DataRow(0x00, 0xC000)]
        [DataRow(0x01, 0xC040)]
        [DataRow(0xFF, 0xFFC0)]
        public void Sample_StartsAtAddress(int address, int expected)
        {
            Start(address: (byte)address);

            Run(CyclesPerByte);

            Assert.AreEqual(expected, _addresses.Single());
        }

        [TestMethod]
        [DataRow(0x00, 1)]
        [DataRow(0x01, 17)]
        [DataRow(0xFF, 4081)]
        public void Sample_EndsAfterLength(int length, int expected)
        {
            Start(length: (byte)length);

            Run(CyclesPerByte * (expected + 10));

            CollectionAssert.AreEqual(Enumerable.Range(0xC000, expected).ToArray(), _addresses);
            Assert.IsFalse(_dmc.IsPlaying);
        }

        /// <summary>
        ///     The highest bit of the address is always set, so it doesn't continue in RAM
        /// </summary>
        [TestMethod]
        public void Sample_ContinuesAt8000AfterEndOfMemory()
        {
            Start(address: 0xFF, length: 0x04);

            Run(CyclesPerByte * 70);

            CollectionAssert.AreEqual(Enumerable.Range(0xFFC0, 64).Append(0x8000).ToArray(), _addresses);
        }

        /// <summary>
        ///     The output keeps its level when there's nothing left to play
        /// </summary>
        [TestMethod]
        public void Sample_IsFollowedBySilence()
        {
            _dmc.Write(1, 64);
            Start();
            Run(CyclesPerByte * 3, sample: 0xFF);

            var output = Run(CyclesPerByte * 3, sample: 0xFF);

            CollectionAssert.AreEqual(new[] { 80 }, Changes(output));
        }

        /// <summary>
        ///     One byte is read ahead, and the next one is requested as soon as that starts playing
        /// </summary>
        [TestMethod]
        public void Sample_IsReadAhead()
        {
            Start(length: 0x01);

            Run(CyclesPerByte);
            Assert.AreEqual(2, _addresses.Count);

            for (var i = 3; i <= 17; i++)
            {
                Run(CyclesPerByte);
                Assert.AreEqual(i, _addresses.Count);
            }
        }

        /// <summary>
        ///     The first byte is requested 3 or 4 cycles after the write that starts the sample, depending on which of the two
        ///     halves of an APU cycle that's in. It's always the half in which memory can be read.
        ///
        ///     https://www.nesdev.org/wiki/DMA#DMC_DMA
        /// </summary>
        [TestMethod]
        [DataRow(true, 2)]
        [DataRow(false, 3)]
        public void Start_RequestsByteAfterDelay(bool isOddCycle, int cyclesBefore)
        {
            _dmc.Write(0, 0x00);
            _dmc.Start(isOddCycle);

            for (var i = 0; i < cyclesBefore; i++)
            {
                Assert.IsFalse(_dmc.NeedsByte, $"Cycle {i}");
                _dmc.Tick();
            }

            Assert.IsTrue(_dmc.NeedsByte);
        }

        [TestMethod]
        public void Start_WhilePlaying_ContinuesSample()
        {
            Start(length: 0x01);
            Run(CyclesPerByte * 5);

            _dmc.Start(isOddCycle: false);
            Run(CyclesPerByte * 20);

            CollectionAssert.AreEqual(Enumerable.Range(0xC000, 17).ToArray(), _addresses);
        }

        /// <summary>
        ///     A new address and length are for the next sample, not for the one that's playing
        /// </summary>
        [TestMethod]
        public void Start_AfterSampleEnded_PlaysNewOne()
        {
            Start(length: 0x01);
            _dmc.Write(2, 0x02);
            _dmc.Write(3, 0x00);
            Run(CyclesPerByte * 20);
            CollectionAssert.AreEqual(Enumerable.Range(0xC000, 17).ToArray(), _addresses);

            _dmc.Start(isOddCycle: false);
            Run(CyclesPerByte * 3);

            Assert.AreEqual(18, _addresses.Count);
            Assert.AreEqual(0xC080, _addresses.Last());
        }

        /// <summary>
        ///     The byte that was already read still plays
        /// </summary>
        [TestMethod]
        public void Stop_EndsSampleAfterBytesAlreadyRead()
        {
            Start(length: 0x01);
            Run(CyclesPerByte, sample: 0xFF);
            _dmc.Write(1, 0);

            _dmc.Stop();

            Assert.IsFalse(_dmc.IsPlaying);
            Assert.AreEqual(2, _addresses.Count);
            Run(CyclesPerByte * 5, sample: 0xFF);
            Assert.AreEqual(2, _addresses.Count);

            //7 more bits of the first byte and all 8 of the second
            Assert.AreEqual(15 * 2, _dmc.Output);
        }

        [TestMethod]
        public void Loop_StartsOverWithoutIRQ()
        {
            Start(Fastest | Loop | EnableIRQ, length: 0x01);

            Run(CyclesPerByte * 40);

            var once = Enumerable.Range(0xC000, 17).ToArray();
            CollectionAssert.AreEqual(once.Concat(once).ToArray(), _addresses.Take(34).ToArray());
            Assert.IsTrue(_dmc.IsPlaying);
            Assert.IsFalse(_dmc.IRQ);
        }

        /// <summary>
        ///     Some games use this to find out when to change something in the middle of the screen
        /// </summary>
        [TestMethod]
        public void IRQ_IsRequestedOnceLastByteIsRead()
        {
            Start(Fastest | EnableIRQ, length: 0x01);

            for (var cycle = 0; _addresses.Count < 16; cycle++)
            {
                Assert.IsTrue(cycle < CyclesPerByte * 20, "Not requested");
                Run(1);
            }

            Run(CyclesPerByte - 1);
            Assert.IsFalse(_dmc.IRQ);
            Assert.IsTrue(_dmc.IsPlaying);

            Run(1);
            Assert.AreEqual(17, _addresses.Count);
            Assert.IsTrue(_dmc.IRQ);
            Assert.IsFalse(_dmc.IsPlaying);
        }

        [TestMethod]
        public void IRQ_CanBeAcknowledged()
        {
            Start(Fastest | EnableIRQ);
            Run(CyclesPerByte);
            Assert.IsTrue(_dmc.IRQ);

            _dmc.AcknowledgeIRQ();

            Assert.IsFalse(_dmc.IRQ);
            Run(CyclesPerByte * 3);
            Assert.IsFalse(_dmc.IRQ);
        }

        [TestMethod]
        [DataRow(Fastest, false, DisplayName = "Disabling it also acknowledges it")]
        [DataRow(Fastest | EnableIRQ, true, DisplayName = "Changing only the rate doesn't")]
        public void IRQ_EndsWhenDisabled(int control, bool expected)
        {
            Start(EnableIRQ);
            Run(CyclesPerByte);
            Assert.IsTrue(_dmc.IRQ);

            _dmc.Write(0, (byte)control);

            Assert.AreEqual(expected, _dmc.IRQ);
        }

        [TestMethod]
        public void IRQ_IsNotRequestedUnlessEnabled()
        {
            Start();

            Run(CyclesPerByte * 3);

            Assert.IsFalse(_dmc.IRQ);
        }
    }
}
