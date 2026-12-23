namespace ADNES.Enums
{
    /// <summary>
    ///     Enum to represent the current state of ADNES
    /// </summary>
    public enum EmulatorState
    {
        /// <summary>
        ///     Turned off
        /// </summary>
        Stopped,

        /// <summary>
        ///     Turned on, with frames being passed on as they're completed
        /// </summary>
        Running,

        /// <summary>
        ///     Turned on, but waiting for <see cref="Emulator.Unpause" />
        /// </summary>
        Paused
    }
}
