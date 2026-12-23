using ADNES.APU.Units;
using ADNES.Common.Extensions;

namespace ADNES.APU.Channels
{
    /// <summary>
    ///     Triangle channel, which plays a triangle wave. Most games use it for bass.
    ///
    ///     https://www.nesdev.org/wiki/APU_Triangle
    /// </summary>
    internal class Triangle
    {
        public readonly LengthCounter LengthCounter = new();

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
                    break;
                case 3:
                    LengthCounter.Load(value >> 3);
                    break;
            }
        }
    }
}
