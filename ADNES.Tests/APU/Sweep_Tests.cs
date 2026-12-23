using System.Linq;
using ADNES.APU.Units;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the sweep, which slides the pitch of a note up or down
    ///     https://www.nesdev.org/wiki/APU_Sweep
    /// </summary>
    [TestClass]
    public class Sweep_Tests
    {
        private const byte Enabled = 0x80;
        private const byte Up = 0x08;

        /// <summary>
        ///     Ticks the sweep and returns the period after each one
        /// </summary>
        private static string Run(Sweep sweep, Timer timer, int ticks) =>
            string.Join(" ", Enumerable.Range(0, ticks).Select(_ =>
            {
                sweep.Tick();
                return timer.Period;
            }));

        [TestMethod]
        public void Down_AddsFractionOfPeriod()
        {
            var timer = new Timer { Period = 400 };
            var sweep = new Sweep(timer, isPulse1: true);

            //Half of the period each time
            sweep.Write(Enabled | 1);

            Assert.AreEqual("600 900 1350 2025 2025", Run(sweep, timer, 5));
        }

        /// <summary>
        ///     The two pulse channels are wired differently, which makes the first subtract 1 more
        /// </summary>
        [TestMethod]
        [DataRow(true, "299 224 167")]
        [DataRow(false, "300 225 169")]
        public void Up_SubtractsFractionOfPeriod(bool isPulse1, string expected)
        {
            var timer = new Timer { Period = 400 };
            var sweep = new Sweep(timer, isPulse1);

            //A quarter of the period each time
            sweep.Write(Enabled | Up | 2);

            Assert.AreEqual(expected, Run(sweep, timer, 3));
        }

        [TestMethod]
        public void Speed_IsSelectedByBits4To6()
        {
            var timer = new Timer { Period = 100 };
            var sweep = new Sweep(timer, isPulse1: true);

            sweep.Write(Enabled | 0x20 | 1);

            Assert.AreEqual("150 150 150 225 225 225 337", Run(sweep, timer, 7));
        }

        [TestMethod]
        public void Write_StartsOver()
        {
            var timer = new Timer { Period = 100 };
            var sweep = new Sweep(timer, isPulse1: true);
            sweep.Write(Enabled | 0x20 | 1);
            Assert.AreEqual("150 150", Run(sweep, timer, 2));

            sweep.Write(Enabled | 0x20 | 1);

            Assert.AreEqual("150 150 150 225", Run(sweep, timer, 4));
        }

        [TestMethod]
        [DataRow(1, DisplayName = "Not enabled")]
        [DataRow((int)Enabled, DisplayName = "No change")]
        public void Disabled_KeepsPeriod(int value)
        {
            var timer = new Timer { Period = 100 };
            var sweep = new Sweep(timer, isPulse1: true);

            sweep.Write((byte)value);

            Assert.AreEqual("100 100 100", Run(sweep, timer, 3));
        }

        /// <summary>
        ///     Notes that are too high are silenced, as are those that would become too low. The latter is the case even if the
        ///     sweep isn't enabled.
        /// </summary>
        [TestMethod]
        [DataRow(7, 0x00, true)]
        [DataRow(8, 0x00, false)]
        [DataRow(0x3FF, 0x00, false)]
        [DataRow(0x400, 0x00, true)]
        [DataRow(0x555, 0x01, false)]
        [DataRow(0x556, 0x01, true)]
        [DataRow(0x7FF, 0x08, false, DisplayName = "Going up")]
        public void IsMuting_IfPeriodIsOutOfRange(int period, int value, bool expected)
        {
            var sweep = new Sweep(new Timer { Period = period }, isPulse1: true);

            sweep.Write((byte)value);

            Assert.AreEqual(expected, sweep.IsMuting);
        }
    }
}
