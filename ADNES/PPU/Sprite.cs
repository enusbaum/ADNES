namespace ADNES.PPU
{
    /// <summary>
    ///     The part of a sprite that's on the scanline being drawn
    ///
    ///     https://www.nesdev.org/wiki/PPU_OAM
    /// </summary>
    /// <param name="x">Position of the left edge</param>
    /// <param name="attributes">Byte 2 of the sprite</param>
    /// <param name="patternLow">Bit 0 of the color of each of the 8 pixels, the leftmost one is in bit 7</param>
    /// <param name="patternHigh">Bit 1 of the color of each of the 8 pixels</param>
    /// <param name="isSpriteZero">Is it the first sprite in OAM?</param>
    internal readonly struct Sprite(byte x, byte attributes, byte patternLow, byte patternHigh, bool isSpriteZero)
    {
        public const byte PaletteMask = 0x03;
        public const byte BehindBackground = 0x20;
        public const byte FlipHorizontally = 0x40;
        public const byte FlipVertically = 0x80;

        public bool IsSpriteZero => isSpriteZero;

        public bool IsBehindBackground => (attributes & BehindBackground) != 0;

        /// <summary>
        ///     Gets the palette (2 bits) and color number (2 bits) at the given position. Color number 0 is transparent.
        /// </summary>
        /// <param name="screenX">Position on the scanline</param>
        public byte GetPixel(int screenX)
        {
            var column = screenX - x;
            if (column is < 0 or > 7) return 0;

            var bit = (attributes & FlipHorizontally) != 0 ? column : 7 - column;
            var color = ((patternHigh >> bit) & 1) << 1 | ((patternLow >> bit) & 1);

            return (byte)((attributes & PaletteMask) << 2 | color);
        }
    }
}
