using System;
using System.Linq;
using ADNES.APU.Output;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for turning the sound of the APU into samples
    /// </summary>
    [TestClass]
    public class AudioOutput_Tests
    {
        private const double CPUCyclesPerFrame = 29780.5;

        /// <summary>
        ///     Plays a sound and returns the samples of it
        /// </summary>
        /// <param name="output"></param>
        /// <param name="frames">Number of video frames to play for</param>
        /// <param name="level">Returns the level for each CPU cycle</param>
        private static short[] Play(AudioOutput output, int frames, Func<int, double> level)
        {
            for (var cycle = 0; cycle < frames * CPUCyclesPerFrame; cycle++)
                output.Add(level(cycle));

            return output.TakeSamples();
        }

        /// <summary>
        ///     The host plays the same number of samples per second at any speed. If frames take longer, there have to be more
        ///     samples in each.
        /// </summary>
        [TestMethod]
        [DataRow(60, 48_000)]
        [DataRow(30, 96_000)]
        public void SampleCount_MatchesFrameRate(int framesPerSecond, int expected) =>
            Assert.AreEqual(expected, Play(new AudioOutput(framesPerSecond), 60, _ => 0).Length, 1);

        [TestMethod]
        public void TakeSamples_ReturnsOnlyNewOnes()
        {
            var output = new AudioOutput(60);
            var first = Play(output, 1, _ => 0);

            Assert.AreEqual(0, output.TakeSamples().Length);

            //The previous ones belong to the host, so they don't change
            Play(output, 1, cycle => cycle / 1000 % 2);
            Assert.IsTrue(first.All(sample => sample == 0));
        }

        [TestMethod]
        public void Tone_IsPlayedAtFullVolume()
        {
            //About 1000 Hz
            var samples = Play(new AudioOutput(60), 10, cycle => cycle / 895 % 2);

            Assert.IsTrue(samples.Skip(4000).Max() > short.MaxValue / 3, "Up");
            Assert.IsTrue(samples.Skip(4000).Min() < -short.MaxValue / 3, "Down");
        }

        /// <summary>
        ///     Some channels keep a level when they stop playing. It can't be heard since a speaker only makes sound when it moves.
        /// </summary>
        [TestMethod]
        public void ConstantLevel_IsSilent()
        {
            var samples = Play(new AudioOutput(60), 10, _ => 1);

            Assert.IsTrue(samples.Skip(4000).All(sample => sample == 0));
        }

        /// <summary>
        ///     The APU changes far more often than there are samples. If those were picked without looking at what's in between,
        ///     sounds that are too high to hear would show up as other, lower ones.
        /// </summary>
        [TestMethod]
        [DataRow(1)]
        [DataRow(18)]
        [DataRow(19)]
        public void TonesTooHighToHear_AreNearlySilent(int cyclesPerLevel)
        {
            var samples = Play(new AudioOutput(60), 10, cycle => cycle / cyclesPerLevel % 2);

            Assert.IsTrue(samples.Skip(4000).Max(sample => Math.Abs((int)sample)) < short.MaxValue / 10);
        }

        [TestMethod]
        public void SuddenChanges_DoNotOverflow()
        {
            var samples = Play(new AudioOutput(60), 10, cycle => cycle / 100_000 % 2 == 0 ? 2 : -2);

            Assert.AreEqual(short.MaxValue, samples.Max());
            Assert.AreEqual(short.MinValue, samples.Min());
        }
    }
}
