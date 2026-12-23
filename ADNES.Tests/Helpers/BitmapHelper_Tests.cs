using System;
using ADNES.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Helpers
{
    /// <summary>
    ///     Unit Tests for converting frames to BMP files
    ///     https://en.wikipedia.org/wiki/BMP_file_format
    /// </summary>
    [TestClass]
    public class BitmapHelper_Tests
    {
        private const int HeaderSize = 54;
        private const int ImageSize = 256 * 240 * 3;

        [TestMethod]
        public void From8bpp_WritesHeader()
        {
            var file = BitmapHelper.From8bpp(new byte[256 * 240]).ToArray();

            Assert.AreEqual(HeaderSize + ImageSize, file.Length);
            Assert.AreEqual((byte)'B', file[0]);
            Assert.AreEqual((byte)'M', file[1]);
            Assert.AreEqual(file.Length, BitConverter.ToInt32(file, 2), "File size");
            Assert.AreEqual(HeaderSize, BitConverter.ToInt32(file, 10), "Offset of the image");
            Assert.AreEqual(40, BitConverter.ToInt32(file, 14), "Size of the second header");
            Assert.AreEqual(256, BitConverter.ToInt32(file, 18), "Width");
            Assert.AreEqual(240, BitConverter.ToInt32(file, 22), "Height");
            Assert.AreEqual(1, BitConverter.ToInt16(file, 26), "Color planes");
            Assert.AreEqual(24, BitConverter.ToInt16(file, 28), "Bits per pixel");
            Assert.AreEqual(0, BitConverter.ToInt32(file, 30), "Compression");
            Assert.AreEqual(ImageSize, BitConverter.ToInt32(file, 34), "Image size");
        }

        /// <summary>
        ///     BMP files start with the bottom row, and each pixel is blue, green and red
        /// </summary>
        [TestMethod]
        [DataRow(0, 0, 239 * 256, DisplayName = "Top left")]
        [DataRow(255, 0, 239 * 256 + 255, DisplayName = "Top right")]
        [DataRow(0, 239, 0, DisplayName = "Bottom left")]
        [DataRow(10, 100, 139 * 256 + 10)]
        public void From8bpp_WritesRowsFromBottomToTop(int x, int y, int expectedPixel)
        {
            var frame = new byte[256 * 240];
            Array.Fill(frame, (byte)0x0F);
            frame[y * 256 + x] = 0x16;

            var image = BitmapHelper.From8bpp(frame)[HeaderSize..].ToArray();

            CollectionAssert.AreEqual(new byte[] { 32, 34, 152 }, image[(expectedPixel * 3)..(expectedPixel * 3 + 3)]);
            Assert.AreEqual(32 + 34 + 152, Sum(image));

            static int Sum(byte[] values)
            {
                var sum = 0;
                foreach (var value in values)
                    sum += value;
                return sum;
            }
        }

        [TestMethod]
        public void FromTintedFrame_WritesTintedColors()
        {
            var frame = new ushort[256 * 240];
            frame[^256] = 0x070; //White with red emphasis, in the bottom left corner

            var file = BitmapHelper.FromTintedFrame(frame).ToArray();

            Assert.AreEqual(HeaderSize + ImageSize, file.Length);
            CollectionAssert.AreEqual(new byte[] { 198, 200, 236 }, file[HeaderSize..(HeaderSize + 3)]);
            CollectionAssert.AreEqual(new byte[] { 84, 84, 84 }, file[^3..]);
        }
    }
}
