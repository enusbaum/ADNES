using ADNES.Cartridge.Mappers;
using ADNES.PPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for PPU timing and rendering
    ///     https://wiki.nesdev.com/w/index.php/PPU_rendering
    /// </summary>
    [TestClass]
    public class Core_Tests
    {
        private const int PPUCTRL = 0x2000;
        private const int PPUMASK = 0x2001;
        private const int OAMADDR = 0x2003;
        private const int OAMDATA = 0x2004;
        private const int PPUADDR = 0x2006;
        private const int PPUDATA = 0x2007;
        private const int PPUSTATUS = 0x2002;
        private const byte IncrementBy32 = 0x04;
        private const byte NMIEnabled = 0x80;
        private const byte VBlankStarted = 0x80;
        private const byte ShowBackground = 0x08;
        private const byte ShowBackgroundInLeftMost = 0x02;
        private const byte ShowSprites = 0x10;
        private const byte SpriteZeroHit = 0x40;

        /// <summary>
        ///     Ticks the PPU until the next frame is ready and returns the number of cycles it took
        /// </summary>
        private static long RunFrame(Core ppu)
        {
            var start = ppu.Cycles;
            do
            {
                ppu.Tick();
            } while (!ppu.FrameReady);

            ppu.FrameReady = false;
            return ppu.Cycles - start;
        }

        private static void SetVRAMAddress(NROM mapper, int address)
        {
            mapper.WriteByte(PPUADDR, (byte)(address >> 8));
            mapper.WriteByte(PPUADDR, (byte)address);
        }

        /// <summary>
        ///     Ticks the PPU from power-on until it's inside of the vertical blank, with the flag set and NMI disabled
        /// </summary>
        private static void RunToVBlank(Core ppu)
        {
            RunFrame(ppu);

            //Scanline 245
            for (var i = 0; i < 245 * 341; i++)
                ppu.Tick();
        }

        [TestMethod]
        public void NMI_EnabledBeforeVBlank_SignalsWhenVBlankStarts()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunFrame(ppu);
            mapper.WriteByte(PPUCTRL, NMIEnabled);

            for (var i = 0; i < 241 * 341; i++)
                ppu.Tick();
            Assert.IsFalse(ppu.NMI);

            ppu.Tick();
            Assert.IsTrue(ppu.NMI);
        }

        /// <summary>
        ///     The flag is set on the second dot of scanline 241 and cleared on the second dot of scanline 261
        ///
        ///     https://wiki.nesdev.com/w/index.php/PPU_frame_timing#VBL_Flag_Timing
        /// </summary>
        [TestMethod]
        [DataRow(241 * 341, false, DisplayName = "Scanline 241, dot 0")]
        [DataRow(241 * 341 + 1, true, DisplayName = "Scanline 241, dot 1")]
        [DataRow(261 * 341, true, DisplayName = "Scanline 261, dot 0")]
        [DataRow(261 * 341 + 1, false, DisplayName = "Scanline 261, dot 1")]
        public void VBlankFlag_IsSetBetweenScanlines241And261(int dots, bool expectedFlag)
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunFrame(ppu);

            for (var i = 0; i < dots; i++)
                ppu.Tick();

            Assert.AreEqual(expectedFlag, (mapper.ReadByte(PPUSTATUS) & VBlankStarted) != 0);
        }

        /// <summary>
        ///     Reading PPUSTATUS right before the flag is set keeps it from being set for the rest of that frame
        /// </summary>
        [TestMethod]
        public void PPUSTATUS_ReadOneDotBeforeVBlank_SuppressesFlagAndNMIForThatFrame()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunFrame(ppu);
            mapper.WriteByte(PPUCTRL, NMIEnabled);
            for (var i = 0; i < 241 * 341; i++)
                ppu.Tick();

            Assert.AreEqual(0, mapper.ReadByte(PPUSTATUS) & VBlankStarted);

            for (var i = 0; i < 341; i++)
            {
                ppu.Tick();
                Assert.IsFalse(ppu.NMI);
            }
            Assert.AreEqual(0, mapper.ReadByte(PPUSTATUS) & VBlankStarted);

            //The next frame isn't affected
            RunFrame(ppu);
            for (var i = 0; i < 241 * 341 + 1; i++)
                ppu.Tick();
            Assert.IsTrue(ppu.NMI);
        }

        [TestMethod]
        public void NMI_PPUSTATUSRead_EndsSignal()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunToVBlank(ppu);
            mapper.WriteByte(PPUCTRL, NMIEnabled);
            Assert.IsTrue(ppu.NMI);

            mapper.ReadByte(PPUSTATUS);

            Assert.IsFalse(ppu.NMI);
        }

        [TestMethod]
        public void NMI_EnabledDuringVBlank_SignalsImmediately()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunToVBlank(ppu);
            Assert.IsFalse(ppu.NMI);

            mapper.WriteByte(PPUCTRL, NMIEnabled);

            Assert.IsTrue(ppu.NMI);
        }

        [TestMethod]
        public void NMI_DisabledDuringVBlank_EndsSignal()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunToVBlank(ppu);
            mapper.WriteByte(PPUCTRL, NMIEnabled);

            mapper.WriteByte(PPUCTRL, 0);
            Assert.IsFalse(ppu.NMI);

            mapper.WriteByte(PPUCTRL, NMIEnabled);
            Assert.IsTrue(ppu.NMI);
        }

        [TestMethod]
        public void NMI_EnabledAfterVBlankFlagIsRead_DoesNotSignal()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunToVBlank(ppu);
            Assert.AreEqual(0x80, mapper.ReadByte(PPUSTATUS) & 0x80);

            mapper.WriteByte(PPUCTRL, NMIEnabled);

            Assert.IsFalse(ppu.NMI);
        }

        [TestMethod]
        public void PPUADDR_FirstWrite_DoesNotChangeAddressUntilSecondWrite()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            SetVRAMAddress(mapper, 0x2005);

            mapper.WriteByte(PPUADDR, 0x21);
            mapper.WriteByte(PPUDATA, 0x77);
            Assert.AreEqual(0x77, ppu.PPUMemory.ReadByte(0x2005));

            mapper.WriteByte(PPUADDR, 0x08);
            mapper.WriteByte(PPUDATA, 0x66);
            Assert.AreEqual(0x66, ppu.PPUMemory.ReadByte(0x2108));
        }

        [TestMethod]
        [DataRow(0x4005, 0x0005)]
        [DataRow(0x6123, 0x2123)]
        [DataRow(0xFF01, 0x3F01)]
        public void PPUDATA_Write_WrapsAddressTo14Bits(int address, int expectedAddress)
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);

            SetVRAMAddress(mapper, address);
            mapper.WriteByte(PPUDATA, 0x2A);

            Assert.AreEqual(0x2A, ppu.PPUMemory.ReadByte(expectedAddress));
        }

        [TestMethod]
        [DataRow((byte)0, 0x3FFF, 0x0000)]
        [DataRow(IncrementBy32, 0x3FF0, 0x0010)]
        public void PPUDATA_Write_IncrementWrapsPastEndOfMemory(byte ctrl, int address, int expectedAddress)
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            mapper.WriteByte(PPUCTRL, ctrl);

            SetVRAMAddress(mapper, address);
            mapper.WriteByte(PPUDATA, 0x11);
            mapper.WriteByte(PPUDATA, 0x22);

            Assert.AreEqual(0x22, ppu.PPUMemory.ReadByte(expectedAddress));
        }

        [TestMethod]
        public void PPUDATA_Read_IncrementWrapsPastEndOfMemory()
        {
            var mapper = new NROM(new byte[1], [0x12, 0x34]);
            _ = new Core(mapper, (oam, _, _) => oam);
            SetVRAMAddress(mapper, 0x3FFF);

            //The first read below $3F00 returns what was left in the read buffer
            mapper.ReadByte(PPUDATA);
            mapper.ReadByte(PPUDATA);

            Assert.AreEqual(0x12, mapper.ReadByte(PPUDATA));
            Assert.AreEqual(0x34, mapper.ReadByte(PPUDATA));
        }

        private static void SetPalette(NROM mapper, int index, byte color)
        {
            SetVRAMAddress(mapper, 0x3F00 + index);
            mapper.WriteByte(PPUDATA, color);
            SetVRAMAddress(mapper, 0x0000);
        }

        private static void AssertFrameIs(byte color, Core ppu)
        {
            for (var i = 0; i < ppu.FrameBuffer.Length; i++)
                Assert.AreEqual(color, ppu.FrameBuffer[i], $"Pixel {i % 256},{i / 256}");
        }

        [TestMethod]
        public void Frame_RenderingDisabled_ShowsBackdropColor()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            SetPalette(mapper, 0, 0x21);
            RunFrame(ppu);

            RunFrame(ppu);

            AssertFrameIs(0x21, ppu);
        }

        [TestMethod]
        public void Frame_RenderingTurnedOff_ReplacesPreviousPicture()
        {
            //Every pixel of tile 0 is color 1
            var chrRom = new byte[0x2000];
            System.Array.Fill(chrRom, (byte)0xFF, 0, 8);
            var mapper = new NROM(new byte[1], chrRom);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            SetPalette(mapper, 0, 0x0F);
            SetPalette(mapper, 1, 0x16);
            mapper.WriteByte(PPUMASK, ShowBackground | ShowBackgroundInLeftMost);
            RunFrame(ppu);
            RunFrame(ppu);
            RunFrame(ppu);
            AssertFrameIs(0x16, ppu);

            mapper.WriteByte(PPUMASK, 0);
            RunFrame(ppu);

            AssertFrameIs(0x0F, ppu);
        }

        [TestMethod]
        public void Frame_RenderingDisabled_Is262ScanlinesOf341Cycles()
        {
            var ppu = new Core(new NROM(new byte[1], null), (oam, _, _) => oam);
            RunFrame(ppu);

            Assert.AreEqual(89342, RunFrame(ppu));
            Assert.AreEqual(89342, RunFrame(ppu));
        }

        [TestMethod]
        public void Frame_RenderingEnabled_SkipsOneCycleEveryOtherFrame()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            mapper.WriteByte(PPUMASK, ShowBackground);
            RunFrame(ppu);

            var first = RunFrame(ppu);
            var second = RunFrame(ppu);

            Assert.AreEqual(1, System.Math.Abs(first - second));
            Assert.AreEqual(89342 + 89341, first + second);
            Assert.AreEqual(first, RunFrame(ppu));
        }

        /// <summary>
        ///     Whether the last dot (340) is skipped depends on if rendering was enabled by dot 337. It takes a few dots
        ///     for PPUMASK to have an effect, and this is the only one that passes the 10-even_odd_timing test ROM.
        ///
        ///     https://wiki.nesdev.com/w/index.php/PPU_frame_timing#Even.2FOdd_Frames
        /// </summary>
        [TestMethod]
        [DataRow(337, true, true, DisplayName = "Enabled at dot 337, skipped")]
        [DataRow(338, true, false, DisplayName = "Enabled at dot 338, not skipped")]
        [DataRow(337, false, false, DisplayName = "Disabled at dot 337, not skipped")]
        [DataRow(338, false, true, DisplayName = "Disabled at dot 338, skipped")]
        public void Frame_RenderingChangedAtEndOfPreRender_DecidesIfLastDotIsSkipped(int dot, bool enabled, bool expectedSkip)
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            RunFrame(ppu);

            //Only one of every two frames skips the dot
            var cycles = 0L;
            for (var frame = 0; frame < 2; frame++)
            {
                mapper.WriteByte(PPUMASK, enabled ? (byte)0 : ShowBackground);
                for (var i = 0; i < 261 * 341 + dot; i++)
                    ppu.Tick();

                mapper.WriteByte(PPUMASK, enabled ? ShowBackground : (byte)0);
                cycles += 261 * 341 + dot + RunFrame(ppu);
            }

            Assert.AreEqual(expectedSkip ? 89342 + 89341 : 89342 * 2, cycles);
        }

        /// <summary>
        ///     Hardware never reports a hit on the last pixel of a scanline
        ///
        ///     https://wiki.nesdev.com/w/index.php/PPU_OAM#Sprite_zero_hits
        /// </summary>
        [TestMethod]
        [DataRow(100, true, DisplayName = "X = 100")]
        [DataRow(248, true, DisplayName = "X = 248 (ends at the last pixel)")]
        [DataRow(254, true, DisplayName = "X = 254")]
        [DataRow(255, false, DisplayName = "X = 255 (only the last pixel)")]
        public void SpriteZeroHit_IsNotReportedOnLastPixelOfScanline(int spriteX, bool expectedHit)
        {
            //Every pixel of tile 0 is opaque, for both the background and the sprite
            var chrRom = new byte[0x2000];
            System.Array.Fill(chrRom, (byte)0xFF, 0, 8);
            var mapper = new NROM(new byte[1], chrRom);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            mapper.WriteByte(OAMADDR, 0);
            foreach (var value in new byte[] { 100, 0, 0, (byte)spriteX }) //Y, Tile, Attributes, X
                mapper.WriteByte(OAMDATA, value);
            mapper.WriteByte(PPUMASK, ShowBackground | ShowSprites);

            RunToVBlank(ppu);

            Assert.AreEqual(expectedHit, (mapper.ReadByte(PPUSTATUS) & SpriteZeroHit) != 0);
        }
    }
}
