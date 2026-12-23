namespace ADNES.APU.Units
{
    /// <summary>
    ///     Silences a channel after a set time, so a game can play a note without having to come back to end it
    ///
    ///     It counts down at every half frame, and the channel is silent once it reaches 0.
    ///
    ///     https://www.nesdev.org/wiki/APU_Length_Counter
    /// </summary>
    internal class LengthCounter
    {
        /// <summary>
        ///     Lengths a game can choose from, in half frames
        /// </summary>
        private static readonly byte[] Lengths =
        [
            10, 254, 20, 2, 40, 4, 80, 6, 160, 8, 60, 10, 14, 12, 26, 14,
            12, 16, 24, 18, 48, 20, 96, 22, 192, 24, 72, 26, 16, 28, 32, 30
        ];

        private byte _halfFramesLeft;
        private bool _isEnabled;

        /// <summary>
        ///     Stops the countdown, so the channel plays until the game silences it
        /// </summary>
        public bool IsHalted { get; set; }

        /// <summary>
        ///     Disabling it silences the channel right away
        /// </summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                _isEnabled = value;
                if (!_isEnabled)
                    _halfFramesLeft = 0;
            }
        }

        /// <summary>
        ///     Whether the channel can still be heard
        /// </summary>
        public bool IsActive => _halfFramesLeft > 0;

        /// <summary>
        ///     Starts counting down from one of the lengths
        /// </summary>
        /// <param name="index">Position in the table of lengths (0-31)</param>
        public void Load(int index)
        {
            if (_isEnabled)
                _halfFramesLeft = Lengths[index];
        }

        /// <summary>
        ///     Counts down, which happens at every half frame
        /// </summary>
        public void Tick()
        {
            if (!IsHalted && _halfFramesLeft > 0)
                _halfFramesLeft--;
        }
    }
}
