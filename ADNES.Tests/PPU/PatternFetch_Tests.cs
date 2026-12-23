using System.Collections.Generic;
using System.Linq;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for when the PPU reads patterns from the cartridge, as some mappers react to it
    ///
    ///     https://www.nesdev.org/wiki/PPU_rendering
    /// </summary>
    [TestClass]
    public class PatternFetch_Tests
    {
        private const int PreRenderScanline = 261;

        /// <summary>
        ///     Keeps track of the reads from the pattern tables
        /// </summary>
        private class RecordingCartridge() : MapperBase(new byte[0x8000], null, NametableMirroring.Vertical)
        {
            public List<int> Reads { get; } = [];

            public override byte ReadByte(int offset)
            {
                if (offset < 0x2000)
                    Reads.Add(offset);

                return base.ReadByte(offset);
            }
        }

        private readonly RecordingCartridge _cartridge = new();
        private readonly TestScreen _screen;

        public PatternFetch_Tests() => _screen = new TestScreen(_cartridge);

        /// <summary>
        ///     Returns the cycle and address of each pattern read on a scanline of the first frame
        /// </summary>
        private List<(int Cycle, int Address)> RunScanline(int scanline, byte control)
        {
            _screen.Read(TestScreen.PPUSTATUS);
            _screen.Write(TestScreen.PPUCTRL, control);
            _screen.Write(TestScreen.PPUSCROLL, 0);
            _screen.Write(TestScreen.PPUSCROLL, 0);
            _screen.Write(TestScreen.PPUMASK, TestScreen.Everything);

            //The PPU starts at the very end of scanline 240
            var scanlinesBefore = scanline == PreRenderScanline ? 20 : 21 + scanline;
            Tick(scanlinesBefore * 341);

            var reads = new List<(int, int)>();
            for (var cycle = 0; cycle <= 340; cycle++)
            {
                _cartridge.Reads.Clear();
                _screen.PPU.Tick();
                reads.AddRange(_cartridge.Reads.Select(address => (cycle, address)));
            }

            return reads;
        }

        [TestMethod]
        public void Background_EachTileTakes8Cycles()
        {
            _screen.SetBackground(nametable: 0, column: 2, row: 0, tile: 0x12);

            var reads = RunScanline(3, TestScreen.BackgroundFromTable1);

            var background = reads.Where(read => read.Cycle is <= 256 or > 320).ToArray();
            var cycles = Enumerable.Range(0, 32).Concat(Enumerable.Range(40, 2)).SelectMany(tile => new[] { tile * 8 + 5, tile * 8 + 7 });
            CollectionAssert.AreEqual(cycles.ToArray(), background.Select(read => read.Cycle).ToArray());
            //The first two tiles of a scanline are read at the end of the previous one
            Assert.AreEqual((5, 0x1123), background[0]);
            Assert.AreEqual((7, 0x112B), background[1]);
        }

        /// <summary>
        ///     The patterns of the 8 sprites are read one after another, once the scanline before them has been drawn
        /// </summary>
        [TestMethod]
        public void Sprites_EachOneTakes8Cycles()
        {
            for (var i = 0; i < 8; i++)
                _screen.SetSprite(i, 0, (byte)(20 - i), (byte)(0x30 + i));

            var reads = RunScanline(22, TestScreen.SpritesFromTable1);

            var sprites = reads.Where(read => read.Cycle is > 256 and <= 320).ToArray();
            //The first sprite is on its third row by now, the next one on its fourth and so on. The last two have ended.
            var expected = Enumerable.Range(0, 6).SelectMany(i => new[]
            {
                (261 + i * 8, 0x1302 + i * 0x11),
                (263 + i * 8, 0x130A + i * 0x11)
            });
            CollectionAssert.AreEqual(expected.ToArray(), sprites[..12]);
            Assert.AreEqual(16, sprites.Length);
        }

        /// <summary>
        ///     The PPU always reads 8 sprites. If there aren't as many on a scanline, the remaining ones are what it uses to clear
        ///     its memory with: tile $FF, on the row that a sprite at Y position $FF that's flipped would be at.
        ///
        ///     Rows 7-14 of every 16 are known because that's when it confuses the MMC2: https://www.nesdev.org/wiki/MMC2#CHR_banking
        /// </summary>
        [TestMethod]
        [DataRow(0, (byte)0x00, 0x0FF6, DisplayName = "8x8, table 0")]
        [DataRow(3, TestScreen.SpritesFromTable1, 0x1FF3, DisplayName = "8x8, table 1")]
        [DataRow(PreRenderScanline, TestScreen.SpritesFromTable1, 0x1FF1, DisplayName = "8x8, pre-render scanline")]
        [DataRow(6, TestScreen.TallSprites, 0x1FF0, DisplayName = "8x16, before row 7")]
        [DataRow(7, TestScreen.TallSprites, 0x1FE7, DisplayName = "8x16, row 7")]
        [DataRow(14, TestScreen.TallSprites, 0x1FE0, DisplayName = "8x16, row 14")]
        [DataRow(15, TestScreen.TallSprites, 0x1FF7, DisplayName = "8x16, after row 14")]
        public void Sprites_UnusedOnesReadTileFF(int scanline, byte control, int expected)
        {
            var reads = RunScanline(scanline, control);

            var sprites = reads.Where(read => read.Cycle is > 256 and <= 320).ToArray();
            CollectionAssert.AreEqual(Enumerable.Repeat(new[] { expected, expected + 8 }, 8).SelectMany(pair => pair).ToArray(),
                sprites.Select(read => read.Address).ToArray());
        }

        /// <summary>
        ///     Games turn rendering off between scanlines to change what's drawn below. Sprites that haven't been read by then
        ///     aren't on the next scanline, and those of the previous one don't come back either.
        /// </summary>
        [TestMethod]
        public void Sprites_RenderingDisabledWhileReading_DrawsOnlyThoseAlreadyRead()
        {
            _screen.SetSolidTile(table: 0, tile: 1, color: 1);
            for (var i = 0; i < 3; i++)
                _screen.SetSprite(i, (byte)(50 + i * 50), 9, 1);

            _screen.Render();
            Tick(12 * 341 + 270);
            _screen.Write(TestScreen.PPUMASK, 0);
            Tick(60);
            _screen.Write(TestScreen.PPUMASK, TestScreen.Everything);
            Tick(341);

            CollectionAssert.AreEqual(new ushort[] { 0x11, 0x11, 0x11 }, SpritePixels(12), "Scanline before");
            CollectionAssert.AreEqual(new ushort[] { 0x11, 0x00, 0x00 }, SpritePixels(13), "Scanline after");
        }

        /// <summary>
        ///     No sprites are found on the pre-render scanline, so the first scanline never has any. The last ones that were
        ///     found are for the scanline below the picture.
        /// </summary>
        [TestMethod]
        public void Sprites_BelowThePicture_AreNotOnTheFirstScanline()
        {
            _screen.SetSolidTile(table: 0, tile: 1, color: 1);
            _screen.SetSprite(0, 50, 238, 1);

            //They would show up in the next frame
            _screen.Render();
            _screen.RunFrame();

            Assert.AreEqual(0x11, _screen.Pixel(50, 239), "Last scanline");
            Assert.AreEqual(0x00, _screen.Pixel(50, 0), "First scanline");
        }

        private ushort[] SpritePixels(int y) => [_screen.Pixel(50, y), _screen.Pixel(100, y), _screen.Pixel(150, y)];

        private void Tick(int cycles)
        {
            for (var i = 0; i < cycles; i++)
                _screen.PPU.Tick();
        }

        [TestMethod]
        [DataRow(240, DisplayName = "Post-render scanline")]
        [DataRow(250, DisplayName = "Vertical blank")]
        public void NothingIsRead_OutsideOfRendering(int scanline) => Assert.AreEqual(0, RunScanline(scanline, 0).Count);
    }
}
