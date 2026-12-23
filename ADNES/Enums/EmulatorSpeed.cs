namespace ADNES.Enums
{
    /// <summary>
    ///     How fast the Emulator runs
    /// </summary>
    public enum EmulatorSpeed
    {
        /// <summary>
        ///     Caps the Emulator at 30fps
        /// </summary>
        Half,

        /// <summary>
        ///     Caps the Emulator at 60fps
        /// </summary>
        Normal,

        /// <summary>
        ///     Uncaps the Emulator, running at maximum speed and without sound
        /// </summary>
        Turbo
    }
}
