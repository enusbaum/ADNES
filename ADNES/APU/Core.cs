using ADNES.APU.Channels;
using ADNES.APU.Output;
using ADNES.Common.Extensions;

namespace ADNES.APU
{
    /// <summary>
    ///     Emulated Audio Processing Unit (APU), which is on the same chip as the CPU
    ///
    ///     It has 5 channels, each of which plays one sound at a time.
    ///
    ///     https://www.nesdev.org/wiki/APU
    /// </summary>
    /// <param name="audioOutput">Where the sound goes, or null if nobody is listening</param>
    internal class Core(AudioOutput audioOutput = null)
    {
        private readonly Pulse _pulse1 = new(isPulse1: true);
        private readonly Pulse _pulse2 = new(isPulse1: false);
        private readonly Triangle _triangle = new();
        private readonly Noise _noise = new();
        private readonly FrameCounter _frameCounter = new();

        /// <summary>
        ///     The only channel that needs something from outside of the APU, which is the memory that its samples are in
        /// </summary>
        public readonly DMC DMC = new();

        /// <summary>
        ///     Alternates every CPU cycle, as parts of the APU run at half the speed of the CPU
        /// </summary>
        private bool _isOddCycle;

        /// <summary>
        ///     Whether the next CPU cycle is one of those that the APU can read memory in, which is every other
        ///
        ///     https://www.nesdev.org/wiki/DMA#Cadence
        /// </summary>
        public bool CanReadMemoryNext => _isOddCycle;

        /// <summary>
        ///     Whether the APU is requesting an interrupt
        /// </summary>
        public bool IRQ => _frameCounter.IRQ || DMC.IRQ;

        /// <summary>
        ///     Handles a write to one of the registers at $4000-$4013, $4015 and $4017
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="value"></param>
        public void Write(int offset, byte value)
        {
            var register = offset % 4;

            switch (offset)
            {
                case <= 0x4003:
                    _pulse1.Write(register, value);
                    break;
                case <= 0x4007:
                    _pulse2.Write(register, value);
                    break;
                case <= 0x400B:
                    _triangle.Write(register, value);
                    break;
                case <= 0x400F:
                    _noise.Write(register, value);
                    break;
                case <= 0x4013:
                    DMC.Write(register, value);
                    break;
                case 0x4015:
                    _pulse1.LengthCounter.IsEnabled = value.IsBitSet(0);
                    _pulse2.LengthCounter.IsEnabled = value.IsBitSet(1);
                    _triangle.LengthCounter.IsEnabled = value.IsBitSet(2);
                    _noise.LengthCounter.IsEnabled = value.IsBitSet(3);

                    if (value.IsBitSet(4))
                        DMC.Start(_isOddCycle);
                    else
                        DMC.Stop();

                    DMC.AcknowledgeIRQ();
                    break;
                case 0x4017:
                    _frameCounter.Write(value, _isOddCycle);
                    break;
            }
        }

        /// <summary>
        ///     Handles a read of $4015, the only register that can be read. It tells which channels are playing and whether an
        ///     interrupt is requested, and acknowledges that of the frame counter.
        /// </summary>
        /// <returns></returns>
        public byte ReadStatus()
        {
            var status = 0;
            if (_pulse1.LengthCounter.IsActive) status |= 1 << 0;
            if (_pulse2.LengthCounter.IsActive) status |= 1 << 1;
            if (_triangle.LengthCounter.IsActive) status |= 1 << 2;
            if (_noise.LengthCounter.IsActive) status |= 1 << 3;
            if (DMC.IsPlaying) status |= 1 << 4;
            if (_frameCounter.IRQ) status |= 1 << 6;
            if (DMC.IRQ) status |= 1 << 7;

            _frameCounter.AcknowledgeIRQ();

            return (byte)status;
        }

        /// <summary>
        ///     Advances one CPU cycle
        /// </summary>
        public void Tick()
        {
            _isOddCycle = !_isOddCycle;

            _triangle.Tick();
            _noise.Tick();
            DMC.Tick();

            if (_isOddCycle)
            {
                _pulse1.Tick();
                _pulse2.Tick();
            }

            _frameCounter.Tick();

            if (_frameCounter.IsQuarterFrame)
            {
                _pulse1.TickQuarterFrame();
                _pulse2.TickQuarterFrame();
                _triangle.TickQuarterFrame();
                _noise.TickQuarterFrame();
            }

            if (_frameCounter.IsHalfFrame)
            {
                _pulse1.TickHalfFrame();
                _pulse2.TickHalfFrame();
                _triangle.TickHalfFrame();
                _noise.TickHalfFrame();
            }

            audioOutput?.Add(Mixer.Mix(_pulse1.Output, _pulse2.Output, _triangle.Output, _noise.Output, DMC.Output));
        }
    }
}
