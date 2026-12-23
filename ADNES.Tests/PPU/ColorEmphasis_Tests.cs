using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ADNES.Tests.PPU.TestScreen;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for the color emphasis bits of PPUMASK, which are part of every pixel
    ///     https://www.nesdev.org/wiki/Colour_emphasis
    /// </summary>
    [TestClass]
    public class ColorEmphasis_Tests
    {
        private const ushort Red = 0x040;
        private const ushort Green = 0x080;
        private const ushort Blue = 0x100;

        private readonly TestScreen _screen = new();

        public ColorEmphasis_Tests()
        {
            _screen.SetSolidTile(0, 1, 3);
            _screen.SetBackground(0, 10, 10, 1);
            _screen.SetSprite(0, 100, 50, 1);
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(EmphasizeRed, Red)]
        [DataRow(EmphasizeGreen, Green)]
        [DataRow(EmphasizeBlue, Blue)]
        [DataRow(EmphasizeRed | EmphasizeGreen | EmphasizeBlue, Red | Green | Blue)]
        public void Emphasis_IsAddedToEveryPixel(int mask, int expected)
        {
            _screen.Render((byte)(Everything | mask));

            Assert.AreEqual(expected | 0x03, _screen.Pixel(80, 80), "Background");
            Assert.AreEqual(expected | 0x13, _screen.Pixel(100, 51), "Sprite");
            Assert.AreEqual(expected | Backdrop, _screen.Pixel(0, 0), "Backdrop");
        }

        /// <summary>
        ///     The PPU still shows the backdrop, and some games turn off rendering while they flash the screen
        /// </summary>
        [TestMethod]
        public void Emphasis_WhileNotRendering_IsAddedToTheBackdrop()
        {
            _screen.WriteVRAM(0x3F00, 0x21);
            _screen.SetVRAMAddress(0);

            _screen.Render(EmphasizeGreen);

            foreach (var pixel in _screen.PPU.FrameBuffer)
                Assert.AreEqual(Green | 0x21, pixel);
        }

        /// <summary>
        ///     Greyscale mode is applied to the color, which is then tinted
        /// </summary>
        [TestMethod]
        public void Emphasis_InGreyscale_TintsTheGrey()
        {
            _screen.Render(Everything | Greyscale | EmphasizeBlue);

            Assert.AreEqual(Blue | 0x10, _screen.Pixel(100, 51));
        }

        /// <summary>
        ///     Games can tint a part of the screen, such as the status bar in The Legend of Prince Valiant
        /// </summary>
        [TestMethod]
        public void Emphasis_ChangedWhileDrawing_AppliesFromThere()
        {
            const int cyclesPerScanline = 341;
            _screen.Render();

            for (var i = 0; i < 100 * cyclesPerScanline; i++)
                _screen.PPU.Tick();
            _screen.Write(PPUMASK, Everything | EmphasizeRed);
            _screen.RunFrame();

            Assert.AreEqual(0x13, _screen.Pixel(100, 51), "Before");
            Assert.AreEqual(Backdrop, _screen.Pixel(255, 98), "Before");
            Assert.AreEqual(Red | Backdrop, _screen.Pixel(0, 102), "After");
            Assert.AreEqual(Red | Backdrop, _screen.Pixel(255, 239), "After");
        }

        /// <summary>
        ///     Unlike greyscale mode, it only changes what the television shows
        /// </summary>
        [TestMethod]
        public void Emphasis_DoesNotChangeWhatTheCPUReads()
        {
            _screen.Write(PPUMASK, EmphasizeRed | EmphasizeGreen | EmphasizeBlue);
            _screen.SetVRAMAddress(0x3F13);

            Assert.AreEqual(0x13, _screen.Read(PPUDATA) & 0x3F);
        }
    }
}
