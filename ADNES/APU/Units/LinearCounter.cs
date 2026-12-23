using ADNES.Common.Extensions;

namespace ADNES.APU.Units
{
    /// <summary>
    ///     Silences the triangle channel after a set time, more precisely than its length counter can
    ///
    ///     It counts down at every quarter frame, and the channel is silent once either counter reaches 0.
    ///
    ///     https://www.nesdev.org/wiki/APU_Triangle
    /// </summary>
    internal class LinearCounter
    {
        private int _quarterFramesLeft;
        private int _length;
        private bool _isRestarting;

        /// <summary>
        ///     Restarts at every tick, so the channel plays until the game silences it
        /// </summary>
        private bool _keepsRestarting;

        /// <summary>
        ///     Whether the channel can still be heard
        /// </summary>
        public bool IsActive => _quarterFramesLeft > 0;

        /// <summary>
        ///     Handles a write to the first register of the triangle channel
        /// </summary>
        /// <param name="value"></param>
        public void Write(byte value)
        {
            _keepsRestarting = value.IsBitSet(7);
            _length = value & 0x7F;
        }

        /// <summary>
        ///     Starts counting down from the length, at the next tick
        /// </summary>
        public void Restart() => _isRestarting = true;

        /// <summary>
        ///     Advances one quarter frame
        /// </summary>
        public void Tick()
        {
            if (_isRestarting)
                _quarterFramesLeft = _length;
            else if (_quarterFramesLeft > 0)
                _quarterFramesLeft--;

            if (!_keepsRestarting)
                _isRestarting = false;
        }
    }
}
