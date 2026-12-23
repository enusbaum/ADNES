using ADNES.APU.Units;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the length counter, which silences a channel after a set time
    ///     https://www.nesdev.org/wiki/APU_Length_Counter
    /// </summary>
    [TestClass]
    public class LengthCounter_Tests
    {
        private static int CountTicksUntilSilent(LengthCounter counter)
        {
            var ticks = 0;
            for (; counter.IsActive; ticks++)
                counter.Tick();

            return ticks;
        }

        /// <summary>
        ///     The even half of the table holds musical note lengths for two tempos, the odd half counts up by 2
        /// </summary>
        [TestMethod]
        [DataRow(0x00, 10)]
        [DataRow(0x01, 254)]
        [DataRow(0x08, 160)]
        [DataRow(0x12, 24)]
        [DataRow(0x1F, 30)]
        public void Load_PicksLengthFromTable(int index, int expectedTicks)
        {
            var counter = new LengthCounter { IsEnabled = true };

            counter.Load(index);

            Assert.AreEqual(expectedTicks, CountTicksUntilSilent(counter));
        }

        [TestMethod]
        public void Tick_WhileHalted_KeepsPlaying()
        {
            var counter = new LengthCounter { IsEnabled = true };
            counter.Load(3); //2 ticks

            counter.IsHalted = true;
            for (var i = 0; i < 10; i++)
                counter.Tick();
            Assert.IsTrue(counter.IsActive);

            counter.IsHalted = false;
            Assert.AreEqual(2, CountTicksUntilSilent(counter));
        }

        [TestMethod]
        public void Disabled_IsSilentAndCannotBeLoaded()
        {
            var counter = new LengthCounter { IsEnabled = true };
            counter.Load(0);

            counter.IsEnabled = false;
            Assert.IsFalse(counter.IsActive);

            counter.Load(0);
            Assert.IsFalse(counter.IsActive);

            //Enabling it doesn't bring back the previous length
            counter.IsEnabled = true;
            Assert.IsFalse(counter.IsActive);
        }
    }
}
