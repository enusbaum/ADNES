using System;

namespace ADNES.APU.Output
{
    /// <summary>
    ///     Lets low tones through, and makes tones quieter the higher they are
    ///
    ///     It's made of a resistor and a capacitor. The capacitor needs time to follow the input, so it can't keep up with fast
    ///     changes.
    ///
    ///     https://en.wikipedia.org/wiki/Low-pass_filter
    /// </summary>
    internal class LowPassFilter
    {
        private readonly double _amountFollowed;
        private double _output;

        /// <param name="frequency">Tones above this frequency become noticeably quieter</param>
        /// <param name="sampleRate">Samples per second</param>
        public LowPassFilter(int frequency, int sampleRate)
        {
            _amountFollowed = 2 * Math.PI * frequency / (sampleRate + 2 * Math.PI * frequency);
        }

        /// <summary>
        ///     Filters one sample
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public double Filter(double input)
        {
            _output += _amountFollowed * (input - _output);
            return _output;
        }
    }
}
