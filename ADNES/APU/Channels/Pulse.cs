using ADNES.APU.Units;
using ADNES.Common.Extensions;

namespace ADNES.APU.Channels
{
    /// <summary>
    ///     Pulse channel, which plays a square wave. There are two, which most games use for melody and harmony.
    ///
    ///     https://www.nesdev.org/wiki/APU_Pulse
    /// </summary>
    internal class Pulse
    {
        /// <summary>
        ///     Shapes of the wave a game can choose from, which differ in how long it's high (1) and low (0)
        ///
        ///     The shorter it's high, the thinner the sound. The last one sounds the same as the second.
        /// </summary>
        private static readonly byte[][] DutyCycles =
        [
            [0, 1, 0, 0, 0, 0, 0, 0],
            [0, 1, 1, 0, 0, 0, 0, 0],
            [0, 1, 1, 1, 1, 0, 0, 0],
            [1, 0, 0, 1, 1, 1, 1, 1]
        ];

        private readonly Timer _timer = new();
        private readonly Envelope _envelope = new();
        private readonly Sweep _sweep;
        private byte[] _dutyCycle = DutyCycles[0];
        private int _step;

        public readonly LengthCounter LengthCounter = new();

        /// <param name="isPulse1">Whether this is the first pulse channel, or the second</param>
        public Pulse(bool isPulse1)
        {
            _sweep = new Sweep(_timer, isPulse1);
        }

        /// <summary>
        ///     Current height of the wave, from 0 to 15
        /// </summary>
        public int Output => LengthCounter.IsActive && !_sweep.IsMuting ? _dutyCycle[_step] * _envelope.Volume : 0;

        /// <summary>
        ///     Handles a write to one of the channel's registers
        /// </summary>
        /// <param name="register">0 to 3, for $4000-$4003 or $4004-$4007</param>
        /// <param name="value"></param>
        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0:
                    _dutyCycle = DutyCycles[value >> 6];
                    LengthCounter.IsHalted = value.IsBitSet(5);
                    _envelope.Write(value);
                    break;
                case 1:
                    _sweep.Write(value);
                    break;
                case 2:
                    _timer.Period = (_timer.Period & 0x700) | value;
                    break;
                case 3:
                    //This also starts a new note
                    _timer.Period = ((value & 0x07) << 8) | (_timer.Period & 0xFF);
                    LengthCounter.Load(value >> 3);
                    _envelope.Restart();
                    _step = 0;
                    break;
            }
        }

        /// <summary>
        ///     Advances the wave, which happens every other CPU cycle
        /// </summary>
        public void Tick()
        {
            if (_timer.Tick())
                _step = (_step + 1) % 8;
        }

        /// <summary>
        ///     Advances the volume, which happens at every quarter frame
        /// </summary>
        public void TickQuarterFrame() => _envelope.Tick();

        /// <summary>
        ///     Advances the length and pitch, which happens at every half frame
        /// </summary>
        public void TickHalfFrame()
        {
            LengthCounter.Tick();
            _sweep.Tick();
        }
    }
}
