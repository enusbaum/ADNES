using System;

namespace ADNES
{
    /// <summary>
    ///     Holds the Emulator at a frame rate by working out how long to wait after each frame
    ///
    ///     Every frame is due at a fixed time after the previous one was due, not after it was completed. Delays always
    ///     take a little longer than asked for, and this way the next one is shorter to make up for it.
    /// </summary>
    /// <param name="framesPerSecond"></param>
    internal class FrameLimiter(int framesPerSecond)
    {
        /// <summary>
        ///     Number of frames we can be behind before we give up on making up for the lost time
        /// </summary>
        private const int MaxFramesBehind = 3;

        private readonly TimeSpan _frameTime = TimeSpan.FromSeconds(1d / framesPerSecond);

        /// <summary>
        ///     When the current frame is due
        /// </summary>
        private TimeSpan _due;

        /// <summary>
        ///     Marks a frame as completed
        /// </summary>
        /// <param name="now">Time elapsed since the Emulator was started</param>
        /// <returns>Time to wait before starting on the next frame, which is zero if we're behind</returns>
        public TimeSpan CompleteFrame(TimeSpan now)
        {
            _due += _frameTime;

            //Start over from here after a long interruption (such as being paused), instead of running at full speed until
            //we've caught up
            if (now - _due > _frameTime * MaxFramesBehind)
                _due = now;

            return _due > now ? _due - now : TimeSpan.Zero;
        }
    }
}
