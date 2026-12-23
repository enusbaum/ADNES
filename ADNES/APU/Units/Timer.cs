namespace ADNES.APU.Units
{
    /// <summary>
    ///     Counts down over and over, to do something once every so many ticks
    ///
    ///     Channels use it to set their pitch: the longer the period, the lower the sound.
    ///
    ///     https://www.nesdev.org/wiki/APU#Glossary
    /// </summary>
    internal class Timer
    {
        private int _ticksLeft;

        /// <summary>
        ///     Number to count down from. As 0 counts too, it takes one more tick than this.
        /// </summary>
        public int Period { get; set; }

        /// <summary>
        ///     Begins a new period without completing the current one
        /// </summary>
        public void Restart() => _ticksLeft = Period;

        /// <summary>
        ///     Counts down
        /// </summary>
        /// <returns>TRUE if this completed a period</returns>
        public bool Tick()
        {
            if (_ticksLeft > 0)
            {
                _ticksLeft--;
                return false;
            }

            Restart();
            return true;
        }
    }
}
