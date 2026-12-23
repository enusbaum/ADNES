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
        public readonly LengthCounter LengthCounter = new();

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
                    LengthCounter.IsHalted = value.IsBitSet(5);
                    break;
                case 3:
                    LengthCounter.Load(value >> 3);
                    break;
            }
        }
    }
}
