using ADNES.APU.Units;
using ADNES.Common.Extensions;

namespace ADNES.APU.Channels
{
    /// <summary>
    ///     Noise channel, which most games use for drums and sound effects such as explosions
    ///
    ///     https://www.nesdev.org/wiki/APU_Noise
    /// </summary>
    internal class Noise
    {
        public readonly LengthCounter LengthCounter = new();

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
                    break;
                case 3:
                    LengthCounter.Load(value >> 3);
                    break;
            }
        }
    }
}
