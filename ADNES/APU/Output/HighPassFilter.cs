using System;

namespace ADNES.APU.Output
{
    /// <summary>
    ///     Lets high tones through, and makes tones quieter the lower they are
    ///
    ///     It's made of a capacitor and a resistor. The capacitor only passes on changes, so a constant level fades to silence.
    ///
    ///     https://en.wikipedia.org/wiki/High-pass_filter
    /// </summary>
    internal class HighPassFilter
    {
        private readonly double _amountKept;
        private double _previousInput;
        private double _output;

        /// <param name="frequency">Tones below this frequency become noticeably quieter</param>
        /// <param name="sampleRate">Samples per second</param>
        public HighPassFilter(int frequency, int sampleRate)
        {
            _amountKept = sampleRate / (sampleRate + 2 * Math.PI * frequency);
        }

        /// <summary>
        ///     Filters one sample
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public double Filter(double input)
        {
            _output = _amountKept * (_output + input - _previousInput);
            _previousInput = input;
            return _output;
        }
    }
}
