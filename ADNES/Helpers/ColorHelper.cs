using System;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace ADNES.Helpers
{
    /// <summary>
    ///     This is a helper class that can convert the 8-bit value from the NES 2C02 PPU to an RGB Color
    ///
    ///     It also takes 9-bit values that include a tint. Bits 6, 7 and 8 of those emphasize red, green and blue.
    /// </summary>
    public static class ColorHelper
    {
        /// <summary>
        ///    The NES 2C02 Color Palette mapped to System.Drawing.Color
        ///
        ///     Array offset is the 8-bit value from the NES 2C02 PPU
        /// </summary>
        public static readonly Color[] ColorPalette = new Color[0x40];

        /// <summary>
        ///    The Color Palette with every tint that games can give it, starting with none
        ///
        ///     Array offset is the 9-bit value from the NES 2C02 PPU
        /// </summary>
        public static readonly Color[] TintedColorPalette = new Color[ColorPalette.Length * 8];

        /// <summary>
        ///     What's left of a component when another one is emphasized. This is the average over all colors of what weakening
        ///     the video signal does to them.
        ///
        ///     https://www.nesdev.org/wiki/NTSC_video#Color_Tint_Bits
        /// </summary>
        private const double Dimmed = 0.84;

        /// <summary>
        ///     Buffer for a full frame of NES color data as 32bpp BMP color data
        /// </summary>
        public static readonly byte[] FrameBuffer = new byte[Emulator.Width * Emulator.Height * 4];

        static ColorHelper()
        {
            ColorPalette[0x0] = Color.FromArgb(84, 84, 84);
            ColorPalette[0x1] = Color.FromArgb(0, 30, 116);
            ColorPalette[0x2] = Color.FromArgb(8, 16, 144);
            ColorPalette[0x3] = Color.FromArgb(48, 0, 136);
            ColorPalette[0x4] = Color.FromArgb(68, 0, 100);
            ColorPalette[0x5] = Color.FromArgb(92, 0, 48);
            ColorPalette[0x6] = Color.FromArgb(84, 4, 0);
            ColorPalette[0x7] = Color.FromArgb(60, 24, 0);
            ColorPalette[0x8] = Color.FromArgb(32, 42, 0);
            ColorPalette[0x9] = Color.FromArgb(8, 58, 0);
            ColorPalette[0xa] = Color.FromArgb(0, 64, 0);
            ColorPalette[0xb] = Color.FromArgb(0, 60, 0);
            ColorPalette[0xc] = Color.FromArgb(0, 50, 60);
            ColorPalette[0xd] = Color.FromArgb(0, 0, 0);
            ColorPalette[0xe] = Color.FromArgb(0, 0, 0);
            ColorPalette[0xf] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x10] = Color.FromArgb(152, 150, 152);
            ColorPalette[0x11] = Color.FromArgb(8, 76, 196);
            ColorPalette[0x12] = Color.FromArgb(48, 50, 236);
            ColorPalette[0x13] = Color.FromArgb(92, 30, 228);
            ColorPalette[0x14] = Color.FromArgb(136, 20, 176);
            ColorPalette[0x15] = Color.FromArgb(160, 20, 100);
            ColorPalette[0x16] = Color.FromArgb(152, 34, 32);
            ColorPalette[0x17] = Color.FromArgb(120, 60, 0);
            ColorPalette[0x18] = Color.FromArgb(84, 90, 0);
            ColorPalette[0x19] = Color.FromArgb(40, 114, 0);
            ColorPalette[0x1a] = Color.FromArgb(8, 124, 0);
            ColorPalette[0x1b] = Color.FromArgb(0, 118, 40);
            ColorPalette[0x1c] = Color.FromArgb(0, 102, 120);
            ColorPalette[0x1d] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x1e] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x1f] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x20] = Color.FromArgb(236, 238, 236);
            ColorPalette[0x21] = Color.FromArgb(76, 154, 236);
            ColorPalette[0x22] = Color.FromArgb(120, 124, 236);
            ColorPalette[0x23] = Color.FromArgb(176, 98, 236);
            ColorPalette[0x24] = Color.FromArgb(228, 84, 236);
            ColorPalette[0x25] = Color.FromArgb(236, 88, 180);
            ColorPalette[0x26] = Color.FromArgb(236, 106, 100);
            ColorPalette[0x27] = Color.FromArgb(212, 136, 32);
            ColorPalette[0x28] = Color.FromArgb(160, 170, 0);
            ColorPalette[0x29] = Color.FromArgb(116, 196, 0);
            ColorPalette[0x2a] = Color.FromArgb(76, 208, 32);
            ColorPalette[0x2b] = Color.FromArgb(56, 204, 108);
            ColorPalette[0x2c] = Color.FromArgb(56, 180, 204);
            ColorPalette[0x2d] = Color.FromArgb(60, 60, 60);
            ColorPalette[0x2e] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x2f] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x30] = Color.FromArgb(236, 238, 236);
            ColorPalette[0x31] = Color.FromArgb(168, 204, 236);
            ColorPalette[0x32] = Color.FromArgb(188, 188, 236);
            ColorPalette[0x33] = Color.FromArgb(212, 178, 236);
            ColorPalette[0x34] = Color.FromArgb(236, 174, 236);
            ColorPalette[0x35] = Color.FromArgb(236, 174, 212);
            ColorPalette[0x36] = Color.FromArgb(236, 180, 176);
            ColorPalette[0x37] = Color.FromArgb(228, 196, 144);
            ColorPalette[0x38] = Color.FromArgb(204, 210, 120);
            ColorPalette[0x39] = Color.FromArgb(180, 222, 120);
            ColorPalette[0x3a] = Color.FromArgb(168, 226, 144);
            ColorPalette[0x3b] = Color.FromArgb(152, 226, 180);
            ColorPalette[0x3c] = Color.FromArgb(160, 214, 228);
            ColorPalette[0x3d] = Color.FromArgb(160, 162, 160);
            ColorPalette[0x3e] = Color.FromArgb(0, 0, 0);
            ColorPalette[0x3f] = Color.FromArgb(0, 0, 0);

            for (var i = 0; i < TintedColorPalette.Length; i++)
            {
                var color = ColorPalette[i % ColorPalette.Length];
                TintedColorPalette[i] = Emphasize(color, (i & 0x40) != 0, (i & 0x80) != 0, (i & 0x100) != 0);
            }
        }

        /// <summary>
        ///     Emphasizing a component doesn't make it brighter, but darkens the other two. With all three, everything is darker.
        ///
        ///     https://www.nesdev.org/wiki/Colour_emphasis
        /// </summary>
        private static Color Emphasize(Color color, bool emphasizeRed, bool emphasizeGreen, bool emphasizeBlue)
        {
            //What emphasizing each of them does to the other two
            var byRed = emphasizeRed ? Dimmed : 1;
            var byGreen = emphasizeGreen ? Dimmed : 1;
            var byBlue = emphasizeBlue ? Dimmed : 1;

            return Color.FromArgb(
                (int)Math.Round(color.R * byGreen * byBlue),
                (int)Math.Round(color.G * byRed * byBlue),
                (int)Math.Round(color.B * byRed * byGreen));
        }

        /// <summary>
        ///     Takes in an 8-bit value representing a color in the NES 2C02 color palette and returns a System.Drawing.Color
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static Color GetColor(byte value) => ColorPalette[value];

        /// <summary>
        ///     Takes in an 8-bit value representing a color in the NES 2C02 color palette and returns a byte[] representing the
        ///     color in BGRA format
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static byte[] GetData(byte value)
        {
            if (value >= ColorPalette.Length)
                throw new OverflowException($"Color Value {value:x} is an invalid NES palette color");

            var color = ColorPalette[value];

            return [color.B, color.G, color.R, 255];
        }

        /// <summary>
        ///     This method takes in a frame from the NES Emulator and converts it using the mapped color palette to a
        ///     32bpp BGRA Bitmap representation in a byte[] array.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public static ReadOnlySpan<byte> GetData(ReadOnlySpan<byte> data)
        {
            for (var i = 0; i < data.Length; i++)
            {
                if (data[i] >= ColorPalette.Length)
                    throw new OverflowException($"Color Value {data[i]:x} is an invalid NES palette color");

                SetPixel(i, ColorPalette[data[i]]);
            }

            return FrameBuffer;
        }

        /// <summary>
        ///     This method takes in a frame from the NES Emulator that includes its tint and converts it using the mapped color
        ///     palette to a 32bpp BGRA Bitmap representation in a byte[] array.
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public static ReadOnlySpan<byte> GetData(ReadOnlySpan<ushort> data)
        {
            for (var i = 0; i < data.Length; i++)
            {
                if (data[i] >= TintedColorPalette.Length)
                    throw new OverflowException($"Color Value {data[i]:x} is an invalid NES palette color");

                SetPixel(i, TintedColorPalette[data[i]]);
            }

            return FrameBuffer;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SetPixel(int index, Color color)
        {
            FrameBuffer[index * 4] = color.B;
            FrameBuffer[index * 4 + 1] = color.G;
            FrameBuffer[index * 4 + 2] = color.R;
            FrameBuffer[index * 4 + 3] = 255;
        }
    }
}
