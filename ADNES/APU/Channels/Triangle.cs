using ADNES.APU.Units;
using ADNES.Common.Extensions;

namespace ADNES.APU.Channels
{
    /// <summary>
    ///     Triangle channel, which plays a triangle wave. Most games use it for bass.
    ///
    ///     It has no volume: it's either playing or it isn't.
    ///
    ///     https://www.nesdev.org/wiki/APU_Triangle
    /// </summary>
    internal class Triangle
    {
        /// <summary>
        ///     The wave goes down and up again in 32 steps
        /// </summary>
        private static readonly byte[] Wave =
        [
            15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0,
            0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
        ];

        private readonly Timer _timer = new();
        private readonly LinearCounter _linearCounter = new();
        private int _step;

        public readonly LengthCounter LengthCounter = new();

        /// <summary>
        ///     Current height of the wave, from 0 to 15
        ///
        ///     When the channel is silent the wave stays where it is, which can't be heard either.
        /// </summary>
        public int Output => Wave[_step];

        /// <summary>
        ///     Handles a write to one of the channel's registers
        /// </summary>
        /// <param name="register">0 to 3, for $4008-$400B</param>
        /// <param name="value"></param>
        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0:
                    LengthCounter.IsHalted = value.IsBitSet(7);
                    _linearCounter.Write(value);
                    break;
                case 2:
                    _timer.Period = (_timer.Period & 0x700) | value;
                    break;
                case 3:
                    //This also starts a new note
                    _timer.Period = ((value & 0x07) << 8) | (_timer.Period & 0xFF);
                    LengthCounter.Load(value >> 3);
                    _linearCounter.Restart();
                    break;
            }
        }

        /// <summary>
        ///     Advances the wave, which happens every CPU cycle
        /// </summary>
        public void Tick()
        {
            if (_timer.Tick() && LengthCounter.IsActive && _linearCounter.IsActive)
                _step = (_step + 1) % Wave.Length;
        }

        /// <summary>
        ///     Advances the linear counter, which happens at every quarter frame
        /// </summary>
        public void TickQuarterFrame() => _linearCounter.Tick();

        /// <summary>
        ///     Advances the length counter, which happens at every half frame
        /// </summary>
        public void TickHalfFrame() => LengthCounter.Tick();
    }
}
