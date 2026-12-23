using System.Linq;
using ADNES.APU.Channels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the noise channel
    ///     https://www.nesdev.org/wiki/APU_Noise
    /// </summary>
    [TestClass]
    public class Noise_Tests
    {
        private const byte ConstantVolume = 0x10;
        private const byte Metallic = 0x80;

        /// <summary>
        ///     Creates a channel that's playing
        /// </summary>
        /// <param name="pitch">Second register: type of noise and period</param>
        /// <param name="control">First register: volume</param>
        private static Noise Play(int pitch, byte control = ConstantVolume | 1)
        {
            var noise = new Noise();
            noise.LengthCounter.IsEnabled = true;
            noise.Write(0, control);
            noise.Write(2, (byte)pitch);
            noise.Write(3, 0x00);
            return noise;
        }

        private static int[] Run(Noise noise, int ticks) =>
            Enumerable.Range(0, ticks).Select(_ =>
            {
                noise.Tick();
                return noise.Output;
            }).ToArray();

        /// <summary>
        ///     The noise isn't really random. These were calculated separately from the emulator.
        /// </summary>
        [TestMethod]
        [DataRow(0x00, "111111111111110111111111111100111111111111010111", DisplayName = "Hiss")]
        [DataRow(Metallic, "111111111111110111111110111110110111111110110110", DisplayName = "Metallic")]
        public void Noise_FollowsSequence(int type, string expected)
        {
            //The shortest period is 4 CPU cycles
            var output = Run(Play(type), expected.Length * 4);

            Assert.AreEqual(expected, string.Concat(output.Where((_, tick) => tick % 4 == 0)));
        }

        /// <summary>
        ///     The metallic noise repeats so quickly that it sounds like a tone
        /// </summary>
        [TestMethod]
        [DataRow(0x00, 32_767, DisplayName = "Hiss")]
        [DataRow(Metallic, 93, DisplayName = "Metallic")]
        public void Noise_Repeats(int type, int length)
        {
            var noise = Play(type);

            var first = Run(noise, length * 4);
            var second = Run(noise, length * 4);

            CollectionAssert.AreEqual(first, second);
        }

        [TestMethod]
        [DataRow(0, 4)]
        [DataRow(1, 8)]
        [DataRow(2, 16)]
        [DataRow(3, 32)]
        [DataRow(4, 64)]
        [DataRow(5, 96)]
        [DataRow(6, 128)]
        [DataRow(7, 160)]
        [DataRow(8, 202)]
        [DataRow(9, 254)]
        [DataRow(10, 380)]
        [DataRow(11, 508)]
        [DataRow(12, 762)]
        [DataRow(13, 1016)]
        [DataRow(14, 2034)]
        [DataRow(15, 4068)]
        public void Period_IsSelectedFromTable(int index, int expected)
        {
            var output = Run(Play(index), expected * 20);

            //The first time that the channel is silent is step 14, which lasts for a single one
            Assert.AreEqual(expected * 14, output.TakeWhile(x => x == 1).Count());
            Assert.AreEqual(expected, output.Count(x => x == 0));
        }

        [TestMethod]
        public void LastRegister_RestartsEnvelope()
        {
            var noise = Play(0, control: 0x00);
            noise.TickQuarterFrame();
            noise.TickQuarterFrame();
            Assert.AreEqual(14, Run(noise, 1)[0]);

            noise.Write(3, 0x00);
            noise.TickQuarterFrame();

            Assert.AreEqual(15, Run(noise, 1)[0]);
        }

        [TestMethod]
        public void Silent_WhenLengthCounterEnds()
        {
            var noise = Play(0);
            Assert.AreEqual(1, Run(noise, 1)[0]);

            noise.LengthCounter.IsEnabled = false;

            Assert.IsTrue(Run(noise, 1000).All(x => x == 0));
        }
    }
}
