using ADNES.APU.Units;
using ADNES.Common.Extensions;

namespace ADNES.APU.Channels
{
    /// <summary>
    ///     Noise channel, which most games use for drums and sound effects such as explosions
    ///
    ///     It switches between silence and its volume in an order that seems random. A game chooses how fast, which makes the
    ///     noise high or low.
    ///
    ///     https://www.nesdev.org/wiki/APU_Noise
    /// </summary>
    internal class Noise
    {
        /// <summary>
        ///     Periods a game can choose from, in CPU cycles
        /// </summary>
        private static readonly int[] Periods =
        [
            4, 8, 16, 32, 64, 96, 128, 160, 202, 254, 380, 508, 762, 1016, 2034, 4068
        ];

        private readonly Timer _timer = new();
        private readonly Envelope _envelope = new();

        /// <summary>
        ///     The 15 bits that the noise comes from, which can't all be 0 or it would stay silent
        /// </summary>
        private int _shiftRegister = 1;

        /// <summary>
        ///     Repeats a short part of the noise, which sounds metallic instead of like a hiss
        /// </summary>
        private bool _isMetallic;

        public readonly LengthCounter LengthCounter = new();

        /// <summary>
        ///     Current level, from 0 to 15
        /// </summary>
        public int Output => LengthCounter.IsActive && (_shiftRegister & 1) == 0 ? _envelope.Volume : 0;

        /// <summary>
        ///     Handles a write to one of the channel's registers
        /// </summary>
        /// <param name="register">0 to 3, for $400C-$400F</param>
        /// <param name="value"></param>
        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0:
                    LengthCounter.IsHalted = value.IsBitSet(5);
                    _envelope.Write(value);
                    break;
                case 2:
                    _isMetallic = value.IsBitSet(7);
                    _timer.Period = Periods[value & 0x0F] - 1;
                    break;
                case 3:
                    LengthCounter.Load(value >> 3);
                    _envelope.Restart();
                    break;
            }
        }

        /// <summary>
        ///     Advances the noise, which happens every CPU cycle
        /// </summary>
        public void Tick()
        {
            if (!_timer.Tick()) return;

            //All bits move one place to the right, and the upper one becomes the XOR of two others
            var otherBit = _isMetallic ? 6 : 1;
            var newBit = (_shiftRegister ^ (_shiftRegister >> otherBit)) & 1;
            _shiftRegister = (_shiftRegister >> 1) | (newBit << 14);
        }

        /// <summary>
        ///     Advances the volume, which happens at every quarter frame
        /// </summary>
        public void TickQuarterFrame() => _envelope.Tick();

        /// <summary>
        ///     Advances the length counter, which happens at every half frame
        /// </summary>
        public void TickHalfFrame() => LengthCounter.Tick();
    }
}
