using System.Linq;
using ADNES.APU.Units;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the linear counter, which ends notes of the triangle channel
    ///     https://www.nesdev.org/wiki/APU_Triangle
    /// </summary>
    [TestClass]
    public class LinearCounter_Tests
    {
        private const byte KeepRestarting = 0x80;

        /// <summary>
        ///     Ticks the counter and returns whether it was active after each one
        /// </summary>
        private static string Run(LinearCounter counter, int ticks) =>
            string.Join(" ", Enumerable.Range(0, ticks).Select(_ =>
            {
                counter.Tick();
                return counter.IsActive ? 1 : 0;
            }));

        [TestMethod]
        public void Counter_StartsAtNextTick()
        {
            var counter = new LinearCounter();
            counter.Write(3);
            Assert.AreEqual("0 0", Run(counter, 2));

            counter.Restart();

            Assert.IsFalse(counter.IsActive);
            Assert.AreEqual("1 1 1 0 0", Run(counter, 5));
        }

        [TestMethod]
        public void Length_UsesLower7Bits()
        {
            var counter = new LinearCounter();
            counter.Write(0x7F);

            counter.Restart();

            Assert.AreEqual(127, Run(counter, 200).Count(x => x == '1'));
        }

        /// <summary>
        ///     The upper bit keeps the counter from running out. Once it's cleared, the countdown begins.
        /// </summary>
        [TestMethod]
        public void KeepRestarting_PlaysUntilCleared()
        {
            var counter = new LinearCounter();
            counter.Write(KeepRestarting | 2);
            counter.Restart();
            Assert.AreEqual("1 1 1 1 1 1", Run(counter, 6));

            counter.Write(2);

            Assert.AreEqual("1 1 0 0", Run(counter, 4));
        }

        [TestMethod]
        public void LengthOfZero_IsSilent()
        {
            var counter = new LinearCounter();
            counter.Write(KeepRestarting);

            counter.Restart();

            Assert.AreEqual("0 0", Run(counter, 2));
        }
    }
}
