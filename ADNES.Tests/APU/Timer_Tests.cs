using System.Linq;
using ADNES.APU.Units;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the timer that the other parts of the APU slow down their clock with
    /// </summary>
    [TestClass]
    public class Timer_Tests
    {
        private static string Run(Timer timer, int ticks) =>
            string.Concat(Enumerable.Range(0, ticks).Select(_ => timer.Tick() ? 'X' : '.'));

        /// <summary>
        ///     It counts down to 0, so it takes one more tick than the period
        /// </summary>
        [TestMethod]
        [DataRow(0, "XXXXXXXX")]
        [DataRow(1, "X.X.X.X.")]
        [DataRow(3, "X...X...")]
        public void Tick_CompletesAfterPeriod(int period, string expected) =>
            Assert.AreEqual(expected, Run(new Timer { Period = period }, 8));

        [TestMethod]
        public void Period_ChangesAfterTheCurrentOne()
        {
            var timer = new Timer { Period = 3 };
            Assert.AreEqual("X.", Run(timer, 2));

            timer.Period = 1;

            Assert.AreEqual("..X.X.", Run(timer, 6));
        }

        [TestMethod]
        public void Restart_BeginsNewPeriod()
        {
            var timer = new Timer { Period = 3 };
            Run(timer, 3);

            timer.Restart();

            Assert.AreEqual("...X...X", Run(timer, 8));
        }
    }
}
