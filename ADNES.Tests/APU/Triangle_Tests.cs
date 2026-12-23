using System.Linq;
using ADNES.APU.Channels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the triangle channel
    ///     https://www.nesdev.org/wiki/APU_Triangle
    /// </summary>
    [TestClass]
    public class Triangle_Tests
    {
        private const byte KeepPlaying = 0x80;

        /// <summary>
        ///     Creates a channel that's playing a note
        /// </summary>
        /// <param name="period">Lower is higher in pitch</param>
        /// <param name="control">First register: how long to play</param>
        private static Triangle Play(int period, byte control)
        {
            var triangle = new Triangle();
            triangle.LengthCounter.IsEnabled = true;
            triangle.Write(0, control);
            triangle.Write(2, (byte)period);
            triangle.Write(3, (byte)(period >> 8));
            triangle.TickQuarterFrame();
            return triangle;
        }

        private static int[] Run(Triangle triangle, int ticks) =>
            Enumerable.Range(0, ticks).Select(_ =>
            {
                triangle.Tick();
                return triangle.Output;
            }).ToArray();

        [TestMethod]
        public void Wave_GoesDownAndUp()
        {
            var triangle = Play(period: 0, KeepPlaying | 1);
            Assert.AreEqual(15, triangle.Output);

            const string expected = "14 13 12 11 10 9 8 7 6 5 4 3 2 1 0 0 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 15";
            Assert.AreEqual(expected, string.Join(" ", Run(triangle, 32)));
            Assert.AreEqual(expected, string.Join(" ", Run(triangle, 32)));
        }

        /// <summary>
        ///     The lower 8 bits of the period are in one register and the upper 3 in another
        /// </summary>
        [TestMethod]
        [DataRow(1)]
        [DataRow(0xFF)]
        [DataRow(0x3A5)]
        public void Period_SelectsLengthOfStep(int period)
        {
            var triangle = Play(period, KeepPlaying | 1);

            var output = Run(triangle, (period + 1) * 32);

            Assert.AreEqual(period + 1, output.Count(x => x == 7) / 2);
            Assert.AreEqual(period + 1, output.TakeWhile(x => x == 14).Count());
        }

        /// <summary>
        ///     The wave stays where it is instead of going back to 0, which would make a clicking noise
        /// </summary>
        [TestMethod]
        public void LengthCounter_StopsWave()
        {
            var triangle = Play(period: 0, KeepPlaying | 1);
            Assert.AreEqual(10, Run(triangle, 5).Last());

            triangle.LengthCounter.IsEnabled = false;

            Assert.IsTrue(Run(triangle, 100).All(x => x == 10));
        }

        [TestMethod]
        public void LinearCounter_StopsWave()
        {
            var triangle = Play(period: 0, control: 1);
            Assert.AreEqual(10, Run(triangle, 5).Last());

            triangle.TickQuarterFrame();

            Assert.IsTrue(triangle.LengthCounter.IsActive);
            Assert.IsTrue(Run(triangle, 100).All(x => x == 10));
        }

        /// <summary>
        ///     Unlike the pulse channels, a new note continues the wave of the previous one
        /// </summary>
        [TestMethod]
        public void LastRegister_RestartsCounterButNotWave()
        {
            var triangle = Play(period: 0, control: 1);
            Run(triangle, 5);
            triangle.TickQuarterFrame();

            triangle.Write(3, 0x00);
            triangle.TickQuarterFrame();

            Assert.AreEqual("9 8 7", string.Join(" ", Run(triangle, 3)));
        }
    }
}
