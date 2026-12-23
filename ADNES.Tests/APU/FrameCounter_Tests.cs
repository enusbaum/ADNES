using System.Collections.Generic;
using ADNES.APU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.APU
{
    /// <summary>
    ///     Unit Tests for the frame counter, the clock that makes notes fade, slide and end
    ///     https://www.nesdev.org/wiki/APU_Frame_Counter
    /// </summary>
    [TestClass]
    public class FrameCounter_Tests
    {
        private const byte FourSteps = 0x00;
        private const byte FiveSteps = 0x80;
        private const byte DisableIRQ = 0x40;

        /// <summary>
        ///     Runs the frame counter and returns the cycles that it completed a quarter or half frame at
        /// </summary>
        private static string Run(FrameCounter counter, int cycles)
        {
            var steps = new List<string>();
            for (var cycle = 1; cycle <= cycles; cycle++)
            {
                counter.Tick();

                if (counter.IsHalfFrame)
                    steps.Add($"{cycle}:Half");
                else if (counter.IsQuarterFrame)
                    steps.Add($"{cycle}:Quarter");
            }

            return string.Join(" ", steps);
        }

        /// <summary>
        ///     Creates a frame counter that has just started over in the given mode
        /// </summary>
        private static FrameCounter Create(byte mode)
        {
            var counter = new FrameCounter();
            counter.Write(mode, isOddCycle: true);
            Run(counter, 3);
            return counter;
        }

        [TestMethod]
        public void FourSteps_RepeatsEveryFrame() =>
            Assert.AreEqual("7457:Quarter 14913:Half 22371:Quarter 29829:Half 37287:Quarter 44743:Half", Run(Create(FourSteps), 45000));

        /// <summary>
        ///     The fifth step makes it slower. Nothing happens where the fourth step would be.
        /// </summary>
        [TestMethod]
        public void FiveSteps_TakesLonger() =>
            Assert.AreEqual("7457:Quarter 14913:Half 22371:Quarter 37281:Half 44739:Quarter", Run(Create(FiveSteps), 45000));

        /// <summary>
        ///     The APU runs at half the speed of the CPU, so it depends on the CPU cycle when a write takes effect
        /// </summary>
        [TestMethod]
        [DataRow(true, 3)]
        [DataRow(false, 4)]
        public void Write_StartsOverAfterDelay(bool isOddCycle, int delay)
        {
            var counter = Create(FourSteps);
            Run(counter, 1000);

            counter.Write(FourSteps, isOddCycle);

            Assert.AreEqual($"{delay + 7457}:Quarter", Run(counter, 10000));
        }

        [TestMethod]
        public void Write_FiveSteps_CompletesHalfFrameRightAway()
        {
            var counter = Create(FourSteps);

            counter.Write(FiveSteps, isOddCycle: true);

            Assert.AreEqual("3:Half 7460:Quarter", Run(counter, 10000));
        }

        [TestMethod]
        public void FourSteps_RequestsIRQAtEndOfFrame()
        {
            var counter = Create(FourSteps);

            Run(counter, 29827);
            Assert.IsFalse(counter.IRQ);

            Run(counter, 1);
            Assert.IsTrue(counter.IRQ);
        }

        [TestMethod]
        [DataRow(FiveSteps)]
        [DataRow(DisableIRQ)]
        public void OtherModes_DoNotRequestIRQ(int mode)
        {
            var counter = Create((byte)mode);

            Run(counter, 100_000);

            Assert.IsFalse(counter.IRQ);
        }

        /// <summary>
        ///     The fifth step is later than the end of a frame with 4
        /// </summary>
        [TestMethod]
        public void Write_FourSteps_DuringFifthStep_DoesNotRequestIRQ()
        {
            var counter = Create(FiveSteps);
            Run(counter, 33000);

            counter.Write(FourSteps, isOddCycle: true);
            Run(counter, 100);

            Assert.IsFalse(counter.IRQ);
        }

        [TestMethod]
        public void IRQ_StaysUntilAcknowledged()
        {
            var counter = Create(FourSteps);
            Run(counter, 29830 + 100);
            Assert.IsTrue(counter.IRQ);

            counter.AcknowledgeIRQ();

            Assert.IsFalse(counter.IRQ);
        }

        [TestMethod]
        [DataRow(DisableIRQ, false)]
        [DataRow(FourSteps, true)]
        [DataRow(FiveSteps, true)]
        public void Write_DisablingIRQ_AlsoAcknowledgesIt(int value, bool expected)
        {
            var counter = Create(FourSteps);
            Run(counter, 29830 + 100);

            counter.Write((byte)value, isOddCycle: true);

            Assert.AreEqual(expected, counter.IRQ);
        }
    }
}
