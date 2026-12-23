namespace ADNES.APU
{
    /// <summary>
    ///     Combines the channels into one sound
    ///
    ///     The channels share two wires, one for both pulse channels and one for the other three. The louder one channel is, the
    ///     less the others on the same wire add to it, so this isn't a simple sum.
    ///
    ///     https://www.nesdev.org/wiki/APU_Mixer
    /// </summary>
    internal static class Mixer
    {
        /// <summary>
        ///     Combines the current output of each channel
        ///
        ///     These are the formulas from the NESdev wiki, rearranged so they don't divide by 0 when a channel is silent
        /// </summary>
        /// <param name="pulse1">0 to 15</param>
        /// <param name="pulse2">0 to 15</param>
        /// <param name="triangle">0 to 15</param>
        /// <param name="noise">0 to 15</param>
        /// <param name="dmc">0 to 127</param>
        /// <returns>Level from 0 to 1</returns>
        public static double Mix(int pulse1, int pulse2, int triangle, int noise, int dmc)
        {
            var pulses = pulse1 + pulse2;
            var others = triangle / 8227d + noise / 12241d + dmc / 22638d;

            return 95.88 * pulses / (8128 + 100 * pulses) +
                   159.79 * others / (1 + 100 * others);
        }
    }
}
