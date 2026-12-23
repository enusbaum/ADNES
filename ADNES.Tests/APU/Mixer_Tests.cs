using ADNES.APU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the mixer, which combines the channels
    ///     https://www.nesdev.org/wiki/APU_Mixer
    /// </summary>
    [TestClass]
    public class Mixer_Tests
    {
        [TestMethod]
        [DataRow(0, 0, 0, 0, 0, 0.0, DisplayName = "Silence")]
        [DataRow(15, 0, 0, 0, 0, 0.1494, DisplayName = "Pulse 1")]
        [DataRow(0, 15, 0, 0, 0, 0.1494, DisplayName = "Pulse 2")]
        [DataRow(0, 0, 15, 0, 0, 0.2464, DisplayName = "Triangle")]
        [DataRow(0, 0, 0, 15, 0, 0.1744, DisplayName = "Noise")]
        [DataRow(0, 0, 0, 0, 127, 0.5743, DisplayName = "DMC")]
        [DataRow(15, 15, 15, 15, 127, 1.0, DisplayName = "Loudest")]
        public void Mix_ReturnsLevel(int pulse1, int pulse2, int triangle, int noise, int dmc, double expected) =>
            Assert.AreEqual(expected, Mixer.Mix(pulse1, pulse2, triangle, noise, dmc), 0.0001);

        /// <summary>
        ///     Channels get quieter as others get louder, which some games use to change the volume of the triangle
        /// </summary>
        [TestMethod]
        public void Mix_IsNotLinear()
        {
            Assert.IsTrue(Mixer.Mix(15, 15, 0, 0, 0) < 2 * Mixer.Mix(15, 0, 0, 0, 0));
            Assert.IsTrue(Mixer.Mix(0, 0, 15, 0, 127) - Mixer.Mix(0, 0, 0, 0, 127) < Mixer.Mix(0, 0, 15, 0, 0) / 2);
        }
    }
}
