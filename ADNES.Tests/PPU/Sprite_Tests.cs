using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ADNES.Tests.PPU.TestScreen;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for rendering sprites
    ///     https://www.nesdev.org/wiki/PPU_OAM
    /// </summary>
    [TestClass]
    public class Sprite_Tests
    {
        private const byte SpriteZeroHit = 0x40;
        private const byte SpriteOverflow = 0x20;

        /// <summary>
        ///     Color 1 of the first sprite palette
        /// </summary>
        private const byte SpriteColor1 = 0x11;

        /// <summary>
        ///     Sprites appear one scanline below their Y position, because they're found while drawing the scanline before
        /// </summary>
        [TestMethod]
        public void Sprite_IsDrawnOneScanlineBelowItsPosition()
        {
            var screen = new TestScreen();
            screen.SetTile(0, 1, "12312312", "30000000", "00000000", "00000000", "00000000", "00000000", "00000000", "20000003");
            screen.SetSprite(0, x: 100, y: 50, tile: 1);

            screen.Render();

            Assert.AreEqual(Backdrop, screen.Pixel(100, 50));
            CollectionAssert.AreEqual(new ushort[] { 0x11, 0x12, 0x13, 0x11, 0x12, 0x13, 0x11, 0x12 }, screen.Pixels(100, 51));
            CollectionAssert.AreEqual(new ushort[] { 0x13, 0, 0, 0, 0, 0, 0, 0 }, screen.Pixels(100, 52));
            CollectionAssert.AreEqual(new ushort[] { 0x12, 0, 0, 0, 0, 0, 0, 0x13 }, screen.Pixels(100, 58));
            Assert.AreEqual(Backdrop, screen.Pixel(100, 59));
        }

        [TestMethod]
        [DataRow(0, 100, 51)]
        [DataRow((int)FlipHorizontally, 107, 51)]
        [DataRow((int)FlipVertically, 100, 58)]
        [DataRow(FlipHorizontally | FlipVertically, 107, 58)]
        public void Sprite_CanBeFlipped(int attributes, int expectedX, int expectedY)
        {
            //Only the top left pixel is visible
            var screen = new TestScreen();
            screen.SetTile(0, 1, "10000000");
            screen.SetSprite(0, x: 100, y: 50, tile: 1, (byte)attributes);

            screen.Render();

            Assert.AreEqual(SpriteColor1, screen.Pixel(expectedX, expectedY));
            Assert.AreEqual(1, CountPixels(screen, SpriteColor1));
        }

        [TestMethod]
        [DataRow(0, 0x13)]
        [DataRow(1, 0x17)]
        [DataRow(2, 0x1B)]
        [DataRow(3, 0x1F)]
        public void Palette_IsSelectedByAttributes(int palette, int expectedColor)
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 3);
            screen.SetSprite(0, x: 100, y: 50, tile: 1, (byte)palette);

            screen.Render();

            Assert.AreEqual((byte)expectedColor, screen.Pixel(100, 51));
        }

        [TestMethod]
        public void PatternTable_IsSelectedByPPUCTRL()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(1, 1, color: 2);
            screen.SetSprite(0, x: 100, y: 50, tile: 1);

            screen.Render();
            Assert.AreEqual(0x11, screen.Pixel(100, 51));

            screen.Render(control: SpritesFromTable1);
            Assert.AreEqual(0x12, screen.Pixel(100, 51));
        }

        /// <summary>
        ///     8x16 sprites use two tiles. Bit 0 of the tile number selects the pattern table instead of PPUCTRL.
        /// </summary>
        [TestMethod]
        [DataRow(4, 0, 0x11, 0x12, DisplayName = "Pattern table 0")]
        [DataRow(5, 0, 0x13, 0x11, DisplayName = "Pattern table 1")]
        [DataRow(4, (int)FlipVertically, 0x12, 0x11, DisplayName = "Flipped")]
        public void TallSprite_UsesTwoTiles(int tile, int attributes, int expectedTop, int expectedBottom)
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 4, color: 1);
            screen.SetSolidTile(0, 5, color: 2);
            screen.SetSolidTile(1, 4, color: 3);
            screen.SetSolidTile(1, 5, color: 1);
            screen.SetSprite(0, x: 100, y: 50, (byte)tile, (byte)attributes);

            screen.Render(control: TallSprites);

            Assert.AreEqual(Backdrop, screen.Pixel(100, 50));
            Assert.AreEqual((byte)expectedTop, screen.Pixel(100, 51));
            Assert.AreEqual((byte)expectedTop, screen.Pixel(100, 58));
            Assert.AreEqual((byte)expectedBottom, screen.Pixel(100, 59));
            Assert.AreEqual((byte)expectedBottom, screen.Pixel(100, 66));
            Assert.AreEqual(Backdrop, screen.Pixel(100, 67));
        }

        [TestMethod]
        [DataRow(252, 100, 4, DisplayName = "Right edge")]
        [DataRow(100, 235, 32, DisplayName = "Bottom edge")]
        [DataRow(100, 239, 0, DisplayName = "Below the screen")]
        [DataRow(100, 255, 0, DisplayName = "Doesn't wrap around to the top")]
        public void Sprite_IsCutOffAtTheEdge(int x, int y, int expectedPixels)
        {
            var screen = new TestScreen();
            screen.SetTile(0, 1, "11111111", x == 252 ? "00000000" : "11111111", x == 252 ? "00000000" : "11111111",
                x == 252 ? "00000000" : "11111111");
            screen.SetSprite(0, (byte)x, (byte)y, tile: 1);

            screen.Render();

            Assert.AreEqual(expectedPixels, CountPixels(screen, SpriteColor1));
        }

        [TestMethod]
        public void LeftColumn_IsHiddenByPPUMASK()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSprite(0, x: 4, y: 50, tile: 1);

            screen.Render(mask: Sprites | SpritesInLeftColumn);
            Assert.AreEqual(SpriteColor1, screen.Pixel(4, 51));

            screen.Render(mask: Sprites);
            Assert.AreEqual(Backdrop, screen.Pixel(7, 51));
            Assert.AreEqual(SpriteColor1, screen.Pixel(8, 51));
        }

        [TestMethod]
        public void Sprites_AreHiddenByPPUMASK()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSprite(0, x: 100, y: 50, tile: 1);

            screen.Render(mask: Background);

            Assert.AreEqual(Backdrop, screen.Pixel(100, 51));
        }

        /// <summary>
        ///     The left half of the background tile is transparent
        /// </summary>
        [TestMethod]
        [DataRow(0, 0x11, DisplayName = "In front")]
        [DataRow((int)BehindBackground, 0x02, DisplayName = "Behind")]
        public void Priority_DecidesIfBackgroundCoversSprite(int attributes, int expectedColor)
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetTile(0, 2, "00002222", "00002222", "00002222", "00002222", "00002222", "00002222", "00002222", "00002222");
            screen.SetBackground(0, column: 10, row: 10, tile: 2);
            screen.SetSprite(0, x: 80, y: 79, tile: 1, (byte)attributes);

            screen.Render();

            Assert.AreEqual(SpriteColor1, screen.Pixel(80, 80));
            Assert.AreEqual((byte)expectedColor, screen.Pixel(84, 80));
        }

        [TestMethod]
        public void OverlappingSprites_FirstOneInOAMIsInFront()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetTile(0, 2, "00002222");
            screen.SetSprite(3, x: 100, y: 50, tile: 2);
            screen.SetSprite(5, x: 100, y: 50, tile: 1);

            screen.Render();

            //Transparent pixels of the first one show the second one
            CollectionAssert.AreEqual(new ushort[] { 0x11, 0x11, 0x11, 0x11, 0x12, 0x12, 0x12, 0x12 }, screen.Pixels(100, 51));
        }

        /// <summary>
        ///     The PPU picks a sprite before it looks at the background, so a sprite behind the background hides others that would
        ///     be in front of it. Super Mario Bros. 3 uses this for items that come out of blocks.
        /// </summary>
        [TestMethod]
        public void OverlappingSprites_FirstOneBehindBackground_HidesTheOther()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(0, 2, color: 2);
            screen.SetBackground(0, column: 10, row: 10, tile: 2);
            screen.SetSprite(0, x: 80, y: 79, tile: 1, BehindBackground);
            screen.SetSprite(1, x: 80, y: 79, tile: 1);

            screen.Render();

            Assert.AreEqual(0x02, screen.Pixel(80, 80));
        }

        [TestMethod]
        public void Scanline_ShowsTheFirst8Sprites()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            for (var i = 0; i < 10; i++)
                screen.SetSprite(i, (byte)(i * 20), y: 50, tile: 1);

            screen.Render();

            Assert.AreEqual(SpriteColor1, screen.Pixel(7 * 20, 51));
            Assert.AreEqual(Backdrop, screen.Pixel(8 * 20, 51));
            Assert.AreEqual(Backdrop, screen.Pixel(9 * 20, 51));
        }

        [TestMethod]
        [DataRow(8, 0, 0)]
        [DataRow(9, 0, (int)SpriteOverflow)]
        [DataRow(9, 1, 0, DisplayName = "9 sprites on different scanlines")]
        public void Overflow_IsReportedForMoreThan8SpritesOnAScanline(int sprites, int distance, int expectedFlag)
        {
            var screen = new TestScreen();
            for (var i = 0; i < sprites; i++)
                screen.SetSprite(i, x: 0, (byte)(50 + i * distance), tile: 0);

            screen.Render();
            RunToVerticalBlank(screen);

            Assert.AreEqual((byte)expectedFlag, (byte)(screen.Read(PPUSTATUS) & SpriteOverflow));
        }

        /// <summary>
        ///     Once 8 sprites are found, the PPU mistakenly moves on to another byte with each sprite it checks, so it compares
        ///     tile numbers, attributes and X positions to the scanline as if they were Y positions
        ///
        ///     https://www.nesdev.org/wiki/PPU_sprite_evaluation#Sprite_overflow_bug
        /// </summary>
        [TestMethod]
        [DataRow(8, 50, 0, 0, 0, true, DisplayName = "Sprite 8, Y position")]
        [DataRow(9, 50, 0, 0, 0, false, DisplayName = "Sprite 9, Y position is missed")]
        [DataRow(9, 255, 50, 0, 0, true, DisplayName = "Sprite 9, tile")]
        [DataRow(10, 255, 0, 50, 0, true, DisplayName = "Sprite 10, attributes")]
        [DataRow(11, 255, 0, 0, 50, true, DisplayName = "Sprite 11, X position")]
        [DataRow(12, 50, 0, 0, 0, true, DisplayName = "Sprite 12, Y position again")]
        public void Overflow_ChecksTheWrongBytesAfter8Sprites(int sprite, int y, int tile, int attributes, int x, bool expected)
        {
            var screen = new TestScreen();
            for (var i = 0; i < 64; i++)
                screen.SetSprite(i, x: 0, y: (byte)(i < 8 ? 50 : 255), tile: 0);
            screen.SetSprite(sprite, (byte)x, (byte)y, (byte)tile, (byte)attributes);

            screen.Render();
            RunToVerticalBlank(screen);

            Assert.AreEqual(expected, (screen.Read(PPUSTATUS) & SpriteOverflow) != 0);
        }

        /// <summary>
        ///     The PPU starts looking on dot 65. It takes 8 dots for each sprite on the scanline and 2 for the others.
        /// </summary>
        [TestMethod]
        [DataRow(0, 65 + 8 * 8 + 1, DisplayName = "First 9 sprites")]
        [DataRow(10, 65 + 10 * 2 + 8 * 8 + 1, DisplayName = "After 10 other sprites")]
        public void Overflow_IsReportedWhenThe9thSpriteIsFound(int firstSprite, int expectedDot)
        {
            var screen = new TestScreen();
            for (var i = firstSprite; i < firstSprite + 9; i++)
                screen.SetSprite(i, x: 0, y: 50, tile: 0);
            screen.Render();

            Tick(screen, 50 * 341 + expectedDot - 1);
            Assert.AreEqual(0, screen.Read(PPUSTATUS) & SpriteOverflow);
            Tick(screen, 1);
            Assert.AreEqual(SpriteOverflow, (byte)(screen.Read(PPUSTATUS) & SpriteOverflow));
        }

        /// <summary>
        ///     The tiles of the sprites on a scanline are read at the end of the one before
        /// </summary>
        [TestMethod]
        public void PatternTable_ChangedDuringScanline_AppliesToTheNextOne()
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(1, 1, color: 2);
            screen.SetSprite(0, x: 100, y: 50, tile: 1);
            screen.Render();

            Tick(screen, 53 * 341 + 50);
            screen.Write(PPUCTRL, SpritesFromTable1);
            screen.RunFrame();

            Assert.AreEqual(0x11, screen.Pixel(100, 53));
            Assert.AreEqual(0x12, screen.Pixel(100, 54));
        }

        [TestMethod]
        [DataRow(0, (int)SpriteZeroHit, DisplayName = "Sprite 0")]
        [DataRow(1, 0, DisplayName = "Another sprite")]
        public void SpriteZeroHit_IsOnlyReportedForSprite0(int sprite, int expectedFlag)
        {
            var screen = CreateSpriteOverBackground(sprite);

            screen.Render();
            RunToVerticalBlank(screen);

            Assert.AreEqual((byte)expectedFlag, (byte)(screen.Read(PPUSTATUS) & SpriteZeroHit));
        }

        [TestMethod]
        [DataRow(0, 2, DisplayName = "Transparent sprite")]
        [DataRow(1, 0, DisplayName = "Transparent background")]
        public void SpriteZeroHit_NeedsBothPixelsToBeVisible(int spriteTile, int backgroundTile)
        {
            var screen = CreateSpriteOverBackground(0);
            screen.SetBackground(0, column: 10, row: 10, (byte)backgroundTile);
            screen.SetSprite(0, x: 80, y: 79, (byte)spriteTile);

            screen.Render();
            RunToVerticalBlank(screen);

            Assert.AreEqual(0, screen.Read(PPUSTATUS) & SpriteZeroHit);
        }

        [TestMethod]
        public void SpriteZeroHit_IsReportedBehindBackground()
        {
            var screen = CreateSpriteOverBackground(0);
            screen.SetSprite(0, x: 80, y: 79, tile: 1, BehindBackground);

            screen.Render();
            RunToVerticalBlank(screen);

            Assert.AreEqual(SpriteZeroHit, (byte)(screen.Read(PPUSTATUS) & SpriteZeroHit));
        }

        /// <summary>
        ///     Games wait for this to know which scanline is being drawn
        /// </summary>
        [TestMethod]
        public void SpriteZeroHit_IsReportedWhenThePixelIsDrawn_UntilTheNextFrame()
        {
            var screen = CreateSpriteOverBackground(0);
            screen.Render();

            //Pixel 80 of scanline 80 is drawn on dot 81
            Tick(screen, 80 * 341 + 80);
            Assert.AreEqual(0, screen.Read(PPUSTATUS) & SpriteZeroHit);
            Tick(screen, 1);
            Assert.AreEqual(SpriteZeroHit, (byte)(screen.Read(PPUSTATUS) & SpriteZeroHit));

            //The flags are cleared on dot 1 of the pre-render scanline
            Tick(screen, 181 * 341 - 81);
            Assert.AreEqual(SpriteZeroHit, (byte)(screen.Read(PPUSTATUS) & SpriteZeroHit));
            Tick(screen, 1);
            Assert.AreEqual(0, screen.Read(PPUSTATUS) & SpriteZeroHit);
        }

        [TestMethod]
        [DataRow((int)(Sprites | SpritesInLeftColumn))]
        [DataRow((int)(Background | BackgroundInLeftColumn))]
        public void SpriteZeroHit_NeedsBothToBeEnabled(int mask)
        {
            var screen = CreateSpriteOverBackground(0);

            screen.Render((byte)mask);
            RunToVerticalBlank(screen);

            Assert.AreEqual(0, screen.Read(PPUSTATUS) & SpriteZeroHit);
        }

        private static TestScreen CreateSpriteOverBackground(int sprite)
        {
            var screen = new TestScreen();
            screen.SetSolidTile(0, 1, color: 1);
            screen.SetSolidTile(0, 2, color: 2);
            screen.SetBackground(0, column: 10, row: 10, tile: 2);
            screen.SetSprite(sprite, x: 80, y: 79, tile: 1);
            return screen;
        }

        private static void RunToVerticalBlank(TestScreen screen) => Tick(screen, 242 * 341);

        private static void Tick(TestScreen screen, int dots)
        {
            for (var i = 0; i < dots; i++)
                screen.PPU.Tick();
        }

        private static int CountPixels(TestScreen screen, byte color) =>
            System.Array.FindAll(screen.PPU.FrameBuffer, pixel => pixel == color).Length;
    }
}
