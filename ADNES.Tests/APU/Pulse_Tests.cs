using System.Linq;
using ADNES.APU.Channels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the pulse channels
    ///     https://www.nesdev.org/wiki/APU_Pulse
    /// </summary>
    [TestClass]
    public class Pulse_Tests
    {
        private const byte ConstantVolume = 0x10;

        /// <summary>
        ///     Creates a channel that's playing a note
        /// </summary>
        /// <param name="period">Lower is higher in pitch</param>
        /// <param name="control">First register: duty cycle and volume</param>
        private static Pulse Play(int period, byte control)
        {
            var pulse = new Pulse(isPulse1: true);
            pulse.LengthCounter.IsEnabled = true;
            pulse.Write(0, control);
            pulse.Write(2, (byte)period);
            pulse.Write(3, (byte)(period >> 8));
            return pulse;
        }

        private static string Run(Pulse pulse, int ticks) =>
            string.Join(" ", Enumerable.Range(0, ticks).Select(_ =>
            {
                pulse.Tick();
                return pulse.Output;
            }));

        /// <summary>
        ///     A wave has 8 steps, each of which takes the period + 1. The last one is an inverted 25%, which sounds the same.
        /// </summary>
        [TestMethod]
        [DataRow(0x00, "9 0 0 0 0 0 0 0", DisplayName = "12.5%")]
        [DataRow(0x40, "9 9 0 0 0 0 0 0", DisplayName = "25%")]
        [DataRow(0x80, "9 9 9 9 0 0 0 0", DisplayName = "50%")]
        [DataRow(0xC0, "0 0 9 9 9 9 9 9", DisplayName = "75%")]
        public void DutyCycle_SelectsShapeOfWave(int dutyCycle, string expected)
        {
            var pulse = Play(period: 8, (byte)(dutyCycle | ConstantVolume | 9));

            var output = Run(pulse, 9 * 8 * 2).Split(' ');

            for (var wave = 0; wave < 2; wave++)
                Assert.AreEqual(expected, string.Join(" ", output.Skip(wave * 72).Where((_, tick) => tick % 9 == 0).Take(8)));
        }

        /// <summary>
        ///     The lower 8 bits of the period are in one register and the upper 3 in another
        /// </summary>
        [TestMethod]
        [DataRow(8)]
        [DataRow(0xFF)]
        [DataRow(0x7A5)]
        public void Period_SelectsLengthOfWave(int period)
        {
            var pulse = Play(period, 0x80 | ConstantVolume | 9);

            //Low notes are silent if the sweep could make them any lower, even when it's disabled
            pulse.Write(1, 0x08);

            var output = Run(pulse, (period + 1) * 16).Split(' ');

            //50% duty cycle
            Assert.AreEqual((period + 1) * 8, output.Count(x => x == "9"));
            Assert.AreEqual((period + 1) * 4, output.TakeWhile(x => x == "9").Count());
        }

        [TestMethod]
        public void LastRegister_RestartsWaveAndEnvelope()
        {
            var pulse = Play(period: 8, control: 0x00);
            pulse.TickQuarterFrame();
            pulse.TickQuarterFrame();
            Assert.AreEqual("14 14 14 14 14 14 14 14 14 0 0", Run(pulse, 11));

            pulse.Write(3, 0x00);
            pulse.TickQuarterFrame();

            //The step of the wave starts over, but the timer behind it doesn't
            Assert.AreEqual("0 0 0 0 0 0 0 15", Run(pulse, 8));
        }

        [TestMethod]
        public void Silent_WhenLengthCounterEnds()
        {
            var pulse = Play(period: 8, ConstantVolume | 9);
            Assert.AreEqual("9", Run(pulse, 1));

            pulse.LengthCounter.IsEnabled = false;

            Assert.AreEqual(0, pulse.Output);
        }

        [TestMethod]
        public void Silent_WhenPeriodIsTooShort()
        {
            var pulse = Play(period: 7, ConstantVolume | 9);

            Assert.IsFalse(Run(pulse, 100).Contains('9'));
        }

        [TestMethod]
        public void Sweep_ChangesPitch()
        {
            var pulse = Play(period: 100, 0x80 | ConstantVolume | 9);

            //Half as long again, which is a period of 150
            pulse.Write(1, 0x81);
            pulse.TickHalfFrame();

            Run(pulse, 1);
            Assert.AreEqual(151 * 4, Run(pulse, 151 * 16).Split(' ').SkipWhile(x => x == "9").SkipWhile(x => x == "0").TakeWhile(x => x == "9").Count());
        }
    }
}
