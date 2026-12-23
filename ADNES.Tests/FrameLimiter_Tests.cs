using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests
{
    /// <summary>
    ///     Unit Tests for holding the Emulator at its frame rate
    ///
    ///     These use a simulated clock, so they don't depend on the speed or the timers of the computer they run on
    /// </summary>
    [TestClass]
    public class FrameLimiter_Tests
    {
        private static TimeSpan Milliseconds(double value) => TimeSpan.FromMilliseconds(value);

        /// <summary>
        ///     Renders frames on a simulated clock and returns how many were completed per second
        /// </summary>
        /// <param name="framesPerSecond">Frame rate to hold</param>
        /// <param name="renderTime">Milliseconds it takes to render each frame</param>
        /// <param name="overshoot">Milliseconds that each delay takes longer than asked for</param>
        private static double Simulate(int framesPerSecond, double renderTime, double overshoot)
        {
            const int frames = 600;
            var limiter = new FrameLimiter(framesPerSecond);
            var now = TimeSpan.Zero;

            for (var i = 0; i < frames; i++)
            {
                now += Milliseconds(renderTime);
                var delay = limiter.CompleteFrame(now);

                if (delay > TimeSpan.Zero)
                    now += delay + Milliseconds(overshoot);
            }

            return frames / now.TotalSeconds;
        }

        [TestMethod]
        [DataRow(60, 1, 0, DisplayName = "60 fps, exact delays")]
        [DataRow(60, 1, 1.5, DisplayName = "60 fps, delays overshoot by 1.5 ms")]
        [DataRow(60, 1, 15, DisplayName = "60 fps, delays overshoot by 15 ms")]
        [DataRow(60, 12, 3, DisplayName = "60 fps, slow frames")]
        [DataRow(30, 1, 0, DisplayName = "30 fps, exact delays")]
        [DataRow(30, 1, 1.5, DisplayName = "30 fps, delays overshoot by 1.5 ms")]
        public void CompleteFrame_HoldsFrameRate(int framesPerSecond, double renderTime, double overshoot) =>
            Assert.AreEqual(framesPerSecond, Simulate(framesPerSecond, renderTime, overshoot), 0.2);

        [TestMethod]
        public void CompleteFrame_DelayedFrame_ShortensNextDelay()
        {
            var limiter = new FrameLimiter(50);
            Assert.AreEqual(Milliseconds(19), limiter.CompleteFrame(Milliseconds(1)));

            //The delay ended 5ms late, and rendering took 1ms
            Assert.AreEqual(Milliseconds(14), limiter.CompleteFrame(Milliseconds(26)));
        }

        [TestMethod]
        public void CompleteFrame_BehindSchedule_DoesNotDelay()
        {
            var limiter = new FrameLimiter(50);

            Assert.AreEqual(TimeSpan.Zero, limiter.CompleteFrame(Milliseconds(30)));
        }

        /// <summary>
        ///     Up to 3 frames are made up for
        /// </summary>
        [TestMethod]
        public void CompleteFrame_AfterShortInterruption_CatchesUp()
        {
            //The second frame is due at 40ms, but completed 50ms later
            var limiter = new FrameLimiter(50);
            limiter.CompleteFrame(Milliseconds(1));

            Assert.AreEqual(TimeSpan.Zero, limiter.CompleteFrame(Milliseconds(90)));
            Assert.AreEqual(TimeSpan.Zero, limiter.CompleteFrame(Milliseconds(91)));
            Assert.AreEqual(TimeSpan.Zero, limiter.CompleteFrame(Milliseconds(92)));
            Assert.AreEqual(Milliseconds(7), limiter.CompleteFrame(Milliseconds(93)));
        }

        /// <summary>
        ///     Without this, the game would run at full speed after being paused until it made up for all of that time
        /// </summary>
        [TestMethod]
        public void CompleteFrame_AfterLongInterruption_ContinuesAtFrameRate()
        {
            var limiter = new FrameLimiter(50);
            limiter.CompleteFrame(Milliseconds(1));

            limiter.CompleteFrame(Milliseconds(10_000));

            Assert.AreEqual(Milliseconds(19), limiter.CompleteFrame(Milliseconds(10_001)));
        }
    }
}
