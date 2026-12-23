using ADNES.Common.Extensions;

namespace ADNES.APU.Units
{
    /// <summary>
    ///     Slides the pitch of a pulse channel up or down, by changing the period of its timer
    ///
    ///     https://www.nesdev.org/wiki/APU_Sweep
    /// </summary>
    /// <param name="channelTimer">Timer that sets the pitch of the channel</param>
    /// <param name="isPulse1">The two pulse channels are wired slightly differently</param>
    internal class Sweep(Timer channelTimer, bool isPulse1)
    {
        private const int LowestPeriod = 8;
        private const int HighestPeriod = 0x7FF;

        private readonly Timer _timer = new();
        private bool _isEnabled;
        private bool _isGoingUp;
        private bool _isRestarting;
        private int _shift;

        /// <summary>
        ///     Period that the sweep is about to change to
        /// </summary>
        private int TargetPeriod
        {
            get
            {
                var change = channelTimer.Period >> _shift;

                //A shorter period is a higher pitch
                if (_isGoingUp)
                    return channelTimer.Period - change - (isPulse1 ? 1 : 0);

                return channelTimer.Period + change;
            }
        }

        /// <summary>
        ///     Silences the channel if its pitch is too high, or about to become too low. This is always active, even if the sweep
        ///     isn't enabled.
        /// </summary>
        public bool IsMuting => channelTimer.Period < LowestPeriod || TargetPeriod > HighestPeriod;

        /// <summary>
        ///     Handles a write to the second register of a pulse channel
        /// </summary>
        /// <param name="value"></param>
        public void Write(byte value)
        {
            _isEnabled = value.IsBitSet(7);
            _timer.Period = (value >> 4) & 0x07;
            _isGoingUp = value.IsBitSet(3);
            _shift = value & 0x07;
            _isRestarting = true;
        }

        /// <summary>
        ///     Advances one half frame
        /// </summary>
        public void Tick()
        {
            if (_timer.Tick() && _isEnabled && _shift > 0 && !IsMuting)
                channelTimer.Period = TargetPeriod;

            if (_isRestarting)
            {
                _isRestarting = false;
                _timer.Restart();
            }
        }
    }
}
