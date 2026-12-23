using System.Linq;
using ADNES.APU.Units;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the envelope, which fades out a note
    ///     https://www.nesdev.org/wiki/APU_Envelope
    /// </summary>
    [TestClass]
    public class Envelope_Tests
    {
        private const byte Loop = 0x20;
        private const byte ConstantVolume = 0x10;

        /// <summary>
        ///     Ticks the envelope and returns the volume after each one
        /// </summary>
        private static string Run(Envelope envelope, int ticks) =>
            string.Join(" ", Enumerable.Range(0, ticks).Select(_ =>
            {
                envelope.Tick();
                return envelope.Volume;
            }));

        [TestMethod]
        public void Fade_GoesFromLoudestToSilent()
        {
            var envelope = new Envelope();
            envelope.Write(0x00);

            envelope.Restart();

            Assert.AreEqual("15 14 13 12 11 10 9 8 7 6 5 4 3 2 1 0 0 0", Run(envelope, 18));
        }

        [TestMethod]
        public void Fade_SpeedIsSelectedByLowerBits()
        {
            var envelope = new Envelope();
            envelope.Write(0x02);

            envelope.Restart();

            Assert.AreEqual("15 15 15 14 14 14 13", Run(envelope, 7));
        }

        [TestMethod]
        public void Loop_StartsOverAfterSilence()
        {
            var envelope = new Envelope();
            envelope.Write(Loop);

            envelope.Restart();
            Run(envelope, 14);

            Assert.AreEqual("1 0 15 14", Run(envelope, 4));
        }

        [TestMethod]
        public void Restart_InTheMiddleOfFade_StartsOver()
        {
            var envelope = new Envelope();
            envelope.Write(0x01);
            envelope.Restart();
            Assert.AreEqual("15 15 14 14 13", Run(envelope, 5));

            envelope.Restart();

            Assert.AreEqual("15 15 14", Run(envelope, 3));
        }

        [TestMethod]
        public void ConstantVolume_DoesNotFade()
        {
            var envelope = new Envelope();
            envelope.Write(ConstantVolume | 0x06);

            envelope.Restart();

            Assert.AreEqual("6 6 6", Run(envelope, 3));
        }

        /// <summary>
        ///     The fade goes on in the background, so switching back to it doesn't start at the loudest
        /// </summary>
        [TestMethod]
        public void ConstantVolume_FadeContinuesInBackground()
        {
            var envelope = new Envelope();
            envelope.Write(ConstantVolume);
            envelope.Restart();
            Run(envelope, 5);

            envelope.Write(0x00);

            Assert.AreEqual(11, envelope.Volume);
        }
    }
}
