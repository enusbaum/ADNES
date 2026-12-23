using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ADNES.Tests.PPU.TestScreen;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for rendering and scrolling the background
    ///     https://www.nesdev.org/wiki/PPU_nametables
    ///     https://www.nesdev.org/wiki/PPU_scrolling
    /// </summary>
    [TestClass]
    public class Background_Tests
    {
        [TestMethod]
        public void Tile_IsDrawnLeftToRightAndTopToBottom()
        {
            var screen = new TestScreen();
            screen.SetTile(0, 1, "01230123", "33333333", "00000000", "10000002");
            screen.SetBackground(0, column: 2, row: 3, tile: 1);

            screen.Render();

            CollectionAssert.AreEqual(new ushort[] { 0, 1, 2, 3, 0, 1, 2, 3 }, screen.Pixels(16, 24));
            CollectionAssert.AreEqual(new ushort[] { 3, 3, 3, 3, 3, 3, 3, 3 }, screen.Pixels(16, 25));
            CollectionAssert.AreEqual(new ushort[] { 0, 0, 0, 0, 0, 0, 0, 0 }, screen.Pixels(16, 26));
            CollectionAssert.AreEqual(new ushort[] { 1, 0, 0, 0, 0, 0, 0, 2 }, screen.Pixels(16, 27));
        }

        [TestMethod]
        public void PatternTable_IsSelectedByPPUCTRL()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(1, 1, color: 2);
            screen.SetBackground(0, 0, 0, tile: 1);

            screen.Render();
            Assert.AreEqual(1, screen.Pixel(0, 0));

            screen.Render(control: BackgroundFromTable1);
            Assert.AreEqual(2, screen.Pixel(0, 0));
        }

        /// <summary>
        ///     Each byte of the attribute table is for 32x32 pixels, with 2 bits for the palette of each 16x16 quarter
        /// </summary>
        [TestMethod]
        [DataRow(0x23C0, 0, 0, DisplayName = "First attribute byte")]
        [DataRow(0x23C7, 224, 0, DisplayName = "Last one of the first row")]
        [DataRow(0x23C8, 0, 32, DisplayName = "First one of the second row")]
        [DataRow(0x23DB, 96, 96, DisplayName = "Middle of the screen")]
        public void Palette_IsSelectedByAttributeTable(int address, int left, int top)
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 0, color: 1);
            screen.WriteVRAM(address, 0b11_10_01_00);

            screen.Render();

            Assert.AreEqual(0x01, screen.Pixel(left, top), "Top left");
            Assert.AreEqual(0x05, screen.Pixel(left + 16, top), "Top right");
            Assert.AreEqual(0x09, screen.Pixel(left, top + 16), "Bottom left");
            Assert.AreEqual(0x0D, screen.Pixel(left + 16, top + 16), "Bottom right");

            //They're all the way to the edge of each quarter
            Assert.AreEqual(0x01, screen.Pixel(left + 15, top + 15));
            Assert.AreEqual(0x0D, screen.Pixel(left + 31, top + 31));
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        public void Color0_IsTheBackdropInEveryPalette(int palette)
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x23C0, (byte)palette);

            screen.Render();

            Assert.AreEqual(Backdrop, screen.Pixel(0, 0));
        }

        [TestMethod]
        public void LeftColumn_IsHiddenByPPUMASK()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 0, color: 1);

            screen.Render(mask: Background);

            Assert.AreEqual(Backdrop, screen.Pixel(7, 0));
            Assert.AreEqual(1, screen.Pixel(8, 0));
        }

        /// <summary>
        ///     Scrolling moves the view, so the tile moves the other way
        /// </summary>
        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(1, 0, DisplayName = "Fine X")]
        [DataRow(7, 0, DisplayName = "Highest fine X")]
        [DataRow(8, 0, DisplayName = "Coarse X")]
        [DataRow(29, 0, DisplayName = "Coarse and fine X")]
        [DataRow(0, 1, DisplayName = "Fine Y")]
        [DataRow(0, 7, DisplayName = "Highest fine Y")]
        [DataRow(0, 8, DisplayName = "Coarse Y")]
        [DataRow(0, 77, DisplayName = "Coarse and fine Y")]
        [DataRow(100, 53, DisplayName = "Both directions")]
        public void Scroll_MovesTheView(int scrollX, int scrollY)
        {
            //Only the top left pixel of the tile is visible
            var screen = new TestScreen();
            screen.SetTile(0, 1, "10000000");
            screen.SetBackground(0, column: 20, row: 15, tile: 1);

            screen.Render(scrollX: (byte)scrollX, scrollY: (byte)scrollY);

            Assert.AreEqual(1, screen.Pixel(160 - scrollX, 120 - scrollY));
            Assert.AreEqual(1, System.Array.FindAll(screen.PPU.FrameBuffer, pixel => pixel == 1).Length);
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(1, 1)]
        [DataRow(2, 0)]
        [DataRow(3, 1)]
        public void Nametable_IsSelectedByPPUCTRL(int nametable, int verticallyMirrored)
        {
            var screen = new TestScreen();
            for (var i = 0; i < 2; i++)
            {
                screen.SetSolidTile(0, i + 1, color: i + 1);
                screen.SetBackground(i, 0, 0, tile: (byte)(i + 1));
            }

            screen.Render(control: (byte)nametable);

            Assert.AreEqual(verticallyMirrored + 1, screen.Pixel(0, 0));
        }

        [TestMethod]
        public void ScrollX_ContinuesIntoTheNametableToTheRight()
        {
            var screen = new TestScreen(NametableMirroring.Vertical);
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(0, 2, color: 2);
            screen.SetBackground(0, column: 31, row: 0, tile: 1);
            screen.SetBackground(1, column: 0, row: 0, tile: 2);

            screen.Render(scrollX: 100);

            Assert.AreEqual(1, screen.Pixel(255 - 100, 0));
            Assert.AreEqual(2, screen.Pixel(256 - 100, 0));
        }

        [TestMethod]
        public void ScrollY_ContinuesIntoTheNametableBelow()
        {
            var screen = new TestScreen(NametableMirroring.Horizontal);
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(0, 2, color: 2);
            screen.SetBackground(0, column: 0, row: 29, tile: 1);
            screen.SetBackground(2, column: 0, row: 0, tile: 2);

            screen.Render(scrollY: 100);

            Assert.AreEqual(1, screen.Pixel(0, 239 - 100));
            Assert.AreEqual(2, screen.Pixel(0, 240 - 100));
        }

        /// <summary>
        ///     Rows 30 and 31 are the attribute table, which is drawn as if it were tiles. After that comes the first row of the
        ///     same nametable instead of the one below.
        /// </summary>
        [TestMethod]
        public void ScrollY_StartingInAttributeTable_WrapsToSameNametable()
        {
            var screen = new TestScreen(NametableMirroring.Horizontal);
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(0, 2, color: 2);
            screen.SetBackground(0, column: 0, row: 0, tile: 1);
            screen.SetBackground(2, column: 0, row: 0, tile: 2);

            screen.Render(scrollY: 248);

            Assert.AreEqual(Backdrop, screen.Pixel(0, 7));
            Assert.AreEqual(1, screen.Pixel(0, 8));
        }

        /// <summary>
        ///     Games do this in the middle of a frame for a status bar that doesn't scroll. The horizontal position applies from
        ///     the next scanline, while the vertical one has to wait for the next frame.
        /// </summary>
        [TestMethod]
        public void Scroll_ChangedDuringFrame_OnlyMovesHorizontally()
        {
            var screen = new TestScreen();
            screen.SetTile(0, 1, "10000000", "10000000", "10000000", "10000000", "10000000", "10000000", "10000000", "10000000");
            for (var row = 0; row < 30; row++)
                screen.SetBackground(0, column: 10, (int)row, tile: 1);
            screen.SetTile(0, 2, "20000000");
            screen.SetBackground(0, column: 20, row: 25, tile: 2);
            screen.Render();

            for (var i = 0; i < 100 * 341; i++)
                screen.PPU.Tick();
            screen.Write(PPUSCROLL, 5);
            screen.Write(PPUSCROLL, 50);
            screen.RunFrame();

            Assert.AreEqual(1, screen.Pixel(80, 99));
            Assert.AreEqual(1, screen.Pixel(75, 102));
            Assert.AreEqual(2, screen.Pixel(160 - 5, 200));
        }

        [TestMethod]
        public void Greyscale_OnlyKeepsBrightness()
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x3F00, 0x1A, 0x2C);
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetBackground(0, 1, 0, tile: 1);

            screen.Render(mask: Everything | Greyscale);
            Assert.AreEqual(0x10, screen.Pixel(0, 0));
            Assert.AreEqual(0x20, screen.Pixel(8, 0));

            //It also applies to the backdrop while rendering is disabled
            screen.Render(mask: Greyscale);
            Assert.AreEqual(0x10, screen.Pixel(0, 0));
        }

        /// <summary>
        ///     While rendering is disabled, PPUADDR selects the color that's drawn if it points to a palette
        ///
        ///     https://www.nesdev.org/wiki/PPU_palettes#Backdrop_override
        /// </summary>
        [TestMethod]
        [DataRow(0x3F00, 0x00)]
        [DataRow(0x3F06, 0x06)]
        [DataRow(0x3FFD, 0x1D, DisplayName = "Mirror")]
        [DataRow(0x2006, 0x00, DisplayName = "Not a palette")]
        public void RenderingDisabled_ShowsColorThatPPUADDRPointsTo(int address, int expected)
        {
            var screen = new TestScreen();
            screen.Render(mask: 0);

            screen.SetVRAMAddress(address);
            screen.RunFrame();

            Assert.AreEqual((byte)expected, screen.Pixel(128, 120));
        }
    }
}
