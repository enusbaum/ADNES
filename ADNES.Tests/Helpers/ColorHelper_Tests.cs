using System;
using System.Drawing;
using ADNES.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Helpers
{
    /// <summary>
    ///     Unit Tests for converting NES colors
    ///     https://www.nesdev.org/wiki/PPU_palettes
    /// </summary>
    [TestClass]
    public class ColorHelper_Tests
    {
        [TestMethod]
        [DataRow(0x00, 84, 84, 84, DisplayName = "Gray")]
        [DataRow(0x0F, 0, 0, 0, DisplayName = "Black")]
        [DataRow(0x16, 152, 34, 32, DisplayName = "Red")]
        [DataRow(0x1A, 8, 124, 0, DisplayName = "Green")]
        [DataRow(0x12, 48, 50, 236, DisplayName = "Blue")]
        [DataRow(0x30, 236, 238, 236, DisplayName = "White")]
        public void GetColor_ReturnsRGBColor(int value, int red, int green, int blue)
        {
            Assert.AreEqual(Color.FromArgb(red, green, blue), ColorHelper.GetColor((byte)value));
            CollectionAssert.AreEqual(new byte[] { (byte)blue, (byte)green, (byte)red, 255 }, ColorHelper.GetData((byte)value));
        }

        /// <summary>
        ///     Every column is a hue, and gets brighter with each row. The last two are black.
        /// </summary>
        [TestMethod]
        public void ColorPalette_IsArrangedByHueAndBrightness()
        {
            for (var color = 0; color < 0x40; color++)
            {
                var column = color % 0x10;
                var brightness = Brightness(color);

                if (column >= 0x0E)
                    Assert.AreEqual(0, brightness, $"${color:X2}");
                else if (color >= 0x10 && column != 0x0D)
                    Assert.IsTrue(brightness >= Brightness(color - 0x10), $"${color:X2}");
            }

            static int Brightness(int color)
            {
                var value = ColorHelper.GetColor((byte)color);
                return value.R + value.G + value.B;
            }
        }

        [TestMethod]
        public void GetData_Frame_ConvertsEveryPixelToBGRA()
        {
            var frame = new byte[Emulator.Width * Emulator.Height];
            frame[0] = 0x16;
            frame[1] = 0x12;
            frame[^1] = 0x1A;

            var data = ColorHelper.GetData(frame);

            Assert.AreEqual(Emulator.Width * Emulator.Height * 4, data.Length);
            CollectionAssert.AreEqual(new byte[] { 32, 34, 152, 255 }, data[..4].ToArray());
            CollectionAssert.AreEqual(new byte[] { 236, 50, 48, 255 }, data[4..8].ToArray());
            CollectionAssert.AreEqual(new byte[] { 0, 124, 8, 255 }, data[^4..].ToArray());
        }

        [TestMethod]
        public void LastColor_IsValid()
        {
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 }, ColorHelper.GetData(0x3F));
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 }, ColorHelper.GetData(new byte[] { 0x3F })[..4].ToArray());
        }

        [TestMethod]
        public void InvalidColor_Throws()
        {
            Assert.ThrowsException<OverflowException>(() => ColorHelper.GetData(0x40));
            Assert.ThrowsException<OverflowException>(() => { ColorHelper.GetData(new byte[] { 0x3F, 0x40 }); });
        }

        /// <summary>
        ///     Every emphasis bit darkens the two components that it's not for, so a component is darkened by up to two of them
        ///
        ///     https://www.nesdev.org/wiki/Colour_emphasis
        /// </summary>
        [TestMethod]
        [DataRow(0x030, 236, 238, 236, DisplayName = "None")]
        [DataRow(0x070, 236, 200, 198, DisplayName = "Red")]
        [DataRow(0x0B0, 198, 238, 198, DisplayName = "Green")]
        [DataRow(0x130, 198, 200, 236, DisplayName = "Blue")]
        [DataRow(0x0F0, 198, 200, 167, DisplayName = "Red and green")]
        [DataRow(0x170, 198, 168, 198, DisplayName = "Red and blue")]
        [DataRow(0x1B0, 167, 200, 198, DisplayName = "Green and blue")]
        [DataRow(0x1F0, 167, 168, 167, DisplayName = "All")]
        public void Tint_DarkensTheOtherComponents(int white, int red, int green, int blue)
        {
            Assert.AreEqual(Color.FromArgb(red, green, blue), ColorHelper.TintedColorPalette[white]);
            CollectionAssert.AreEqual(new byte[] { (byte)blue, (byte)green, (byte)red, 255 },
                ColorHelper.GetData(new[] { (ushort)white })[..4].ToArray());
        }

        /// <summary>
        ///     The first 64 are the colors as they are. Emphasizing everything dims all of them, and leaves the last two columns
        ///     black.
        /// </summary>
        [TestMethod]
        public void TintedColorPalette_StartsWithoutTintAndEndsDimmed()
        {
            Assert.AreEqual(0x40, ColorHelper.ColorPalette.Length);
            Assert.AreEqual(0x200, ColorHelper.TintedColorPalette.Length);

            for (var i = 0; i < 0x40; i++)
            {
                var color = ColorHelper.ColorPalette[i];
                var dimmed = ColorHelper.TintedColorPalette[0x1C0 + i];

                Assert.AreEqual(color, ColorHelper.TintedColorPalette[i], $"${i:X2}");
                Assert.AreEqual(color.R * 0.84 * 0.84, dimmed.R, 0.51, $"${i:X2}");
                Assert.AreEqual(color.G * 0.84 * 0.84, dimmed.G, 0.51, $"${i:X2}");
                Assert.AreEqual(color.B * 0.84 * 0.84, dimmed.B, 0.51, $"${i:X2}");
            }
        }

        /// <summary>
        ///     Without any tint, both kinds of frames look the same
        /// </summary>
        [TestMethod]
        public void GetData_TintedFrame_MatchesFrameWithTheSameColors()
        {
            var frame = new byte[Emulator.Width * Emulator.Height];
            for (var i = 0; i < frame.Length; i++)
                frame[i] = (byte)(i % 0x40);

            var expected = ColorHelper.GetData(frame).ToArray();
            var actual = ColorHelper.GetData(Array.ConvertAll(frame, pixel => (ushort)pixel)).ToArray();

            CollectionAssert.AreEqual(expected, actual);
        }

        [TestMethod]
        public void InvalidTintedColor_Throws()
        {
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 }, ColorHelper.GetData(new ushort[] { 0x1FF })[..4].ToArray());
            Assert.ThrowsException<OverflowException>(() => { ColorHelper.GetData(new ushort[] { 0x1FF, 0x200 }); });
        }
    }
}
