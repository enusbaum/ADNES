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
    }
}
