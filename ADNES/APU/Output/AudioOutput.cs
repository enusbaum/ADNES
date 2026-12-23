using System;
using System.Collections.Generic;

namespace ADNES.APU.Output
{
    /// <summary>
    ///     Turns the sound of the APU into samples that a host can play
    ///
    ///     The APU can change its output every CPU cycle, which is about 37 times for each sample. A sample is the average of
    ///     those, because picking just one of them makes high notes sound harsh.
    /// </summary>
    /// <param name="framesPerSecond">Speed that the emulator runs at</param>
    internal class AudioOutput(int framesPerSecond)
    {
        /// <summary>
        ///     The PPU draws 341 x 262 dots, skips one of them every other frame, and has 3 for each CPU cycle
        /// </summary>
        private const double CPUCyclesPerFrame = (341 * 262 - 0.5) / 3;

        /// <summary>
        ///     A real console draws 60.1 frames per second and we draw 60. By going by our own speed there are exactly enough
        ///     samples to keep playing without gaps, and the pitch is only 0.2% lower.
        /// </summary>
        private readonly double _cyclesPerSample = CPUCyclesPerFrame * framesPerSecond / Emulator.AudioSampleRate;

        //What's between the APU and the audio jack
        //https://www.nesdev.org/wiki/APU_Mixer
        private readonly HighPassFilter _highPass90 = new(90, Emulator.AudioSampleRate);
        private readonly HighPassFilter _highPass440 = new(440, Emulator.AudioSampleRate);
        private readonly LowPassFilter _lowPass14000 = new(14_000, Emulator.AudioSampleRate);

        private readonly List<short> _samples = [];
        private double _sum;
        private int _cycles;
        private double _cyclesUntilSample;

        /// <summary>
        ///     Adds the level that the APU is at during one CPU cycle
        /// </summary>
        /// <param name="level"></param>
        public void Add(double level)
        {
            _sum += level;
            _cycles++;

            _cyclesUntilSample--;
            if (_cyclesUntilSample > 0) return;

            AddSample(_sum / _cycles);

            _sum = 0;
            _cycles = 0;

            //Samples don't take a whole number of cycles, so this keeps track of what's left over
            _cyclesUntilSample += _cyclesPerSample;
        }

        /// <summary>
        ///     Returns the samples since the last time this was called
        /// </summary>
        /// <returns></returns>
        public short[] TakeSamples()
        {
            var samples = _samples.ToArray();
            _samples.Clear();
            return samples;
        }

        private void AddSample(double level)
        {
            var filteredLevel = _lowPass14000.Filter(_highPass440.Filter(_highPass90.Filter(level)));

            _samples.Add((short)Math.Clamp(filteredLevel * short.MaxValue, short.MinValue, short.MaxValue));
        }
    }
}
