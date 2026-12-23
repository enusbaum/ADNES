using System;
using ADNES.APU.Output;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the filters that sound goes through on its way out of the console
    /// </summary>
    [TestClass]
    public class Filter_Tests
    {
        private const int SampleRate = 48_000;

        /// <summary>
        ///     Plays a tone through a filter and returns how loud it is afterwards, with 1 being unchanged
        /// </summary>
        private static double Loudness(Func<double, double> filter, int frequency)
        {
            var loudest = 0.0;
            for (var i = 0; i < SampleRate; i++)
            {
                var output = filter(Math.Sin(2 * Math.PI * frequency * i / SampleRate));

                //Leave some time for the filter to settle
                if (i > SampleRate / 2)
                    loudest = Math.Max(loudest, Math.Abs(output));
            }

            return loudest;
        }

        /// <summary>
        ///     At the frequency of the filter itself, a tone loses about 30%
        /// </summary>
        [TestMethod]
        [DataRow(100, 0.10)]
        [DataRow(1_000, 0.707)]
        [DataRow(10_000, 0.94)]
        public void HighPass_KeepsHighTones(int frequency, double expected) =>
            Assert.AreEqual(expected, Loudness(new HighPassFilter(1_000, SampleRate).Filter, frequency), 0.05);

        [TestMethod]
        [DataRow(100, 1.0)]
        [DataRow(1_000, 0.707)]
        [DataRow(10_000, 0.10)]
        public void LowPass_KeepsLowTones(int frequency, double expected) =>
            Assert.AreEqual(expected, Loudness(new LowPassFilter(1_000, SampleRate).Filter, frequency), 0.05);
    }
}
