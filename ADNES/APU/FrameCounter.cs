using ADNES.Common.Extensions;

namespace ADNES.APU
{
    /// <summary>
    ///     The clock behind everything in a note that changes over time: how it fades, slides and ends
    ///
    ///     It divides each video frame in 4 steps, or each 1.25 frames in 5. Despite the name it isn't connected to the PPU,
    ///     it only counts CPU cycles.
    ///
    ///     https://www.nesdev.org/wiki/APU_Frame_Counter
    /// </summary>
    internal class FrameCounter
    {
        /// <summary>
        ///     Cycles since it started over, which it also does shortly before the console runs its first instruction
        /// </summary>
        private int _cycle = CyclesAtPowerOn;

        /// <summary>
        ///     It can be anywhere from 6 to 9
        /// </summary>
        private const int CyclesAtPowerOn = 7;

        private int _cyclesUntilRestart;
        private bool _hasFiveSteps;
        private bool _isIRQDisabled;

        /// <summary>
        ///     Set for one cycle at every step, which is when the envelopes and the linear counter tick
        /// </summary>
        public bool IsQuarterFrame { get; private set; }

        /// <summary>
        ///     Set for one cycle at every other step, which is when the length counters and sweeps tick
        /// </summary>
        public bool IsHalfFrame { get; private set; }

        /// <summary>
        ///     Requests an interrupt after the last of 4 steps, which some games use to keep time
        /// </summary>
        public bool IRQ { get; private set; }

        /// <summary>
        ///     Handles a write to $4017, which selects the number of steps and starts over
        /// </summary>
        /// <param name="value"></param>
        /// <param name="isOddCycle">The APU only reacts every other CPU cycle, so on an odd one it does so sooner</param>
        public void Write(byte value, bool isOddCycle)
        {
            _hasFiveSteps = value.IsBitSet(7);
            _isIRQDisabled = value.IsBitSet(6);
            _cyclesUntilRestart = isOddCycle ? 3 : 4;

            if (_isIRQDisabled)
                IRQ = false;
        }

        /// <summary>
        ///     Ends the request for an interrupt
        /// </summary>
        public void AcknowledgeIRQ() => IRQ = false;

        /// <summary>
        ///     Advances one CPU cycle
        /// </summary>
        public void Tick()
        {
            IsQuarterFrame = false;
            IsHalfFrame = false;

            if (_cyclesUntilRestart > 0 && --_cyclesUntilRestart == 0)
            {
                _cycle = 0;

                //Games can use this to set their own pace, by starting over before the first step is reached
                if (_hasFiveSteps)
                    CompleteHalfFrame();

                return;
            }

            _cycle++;

            switch (_cycle)
            {
                case 7457:
                case 22371:
                    IsQuarterFrame = true;
                    break;
                case 14913:
                case 29829 when !_hasFiveSteps:
                case 37281:
                    CompleteHalfFrame();
                    break;
            }

            if (_hasFiveSteps)
            {
                if (_cycle == 37282)
                    _cycle = 0;

                return;
            }

            if (_cycle is >= 29828 and <= 29830 && !_isIRQDisabled)
                IRQ = true;

            if (_cycle == 29830)
                _cycle = 0;
        }

        /// <summary>
        ///     A half frame is also the end of a quarter frame
        /// </summary>
        private void CompleteHalfFrame()
        {
            IsQuarterFrame = true;
            IsHalfFrame = true;
        }
    }
}
