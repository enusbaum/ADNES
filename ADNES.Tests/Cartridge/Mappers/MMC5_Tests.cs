using System.Linq;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Tests.PPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 5 (MMC5)
    ///     https://www.nesdev.org/wiki/MMC5
    /// </summary>
    [TestClass]
    public class MMC5_Tests
    {
        //Registers
        private const int PRGMode = 0x5100;
        private const int CHRMode = 0x5101;
        private const int PRGRAMProtect1 = 0x5102;
        private const int PRGRAMProtect2 = 0x5103;
        private const int ExRAMMode = 0x5104;
        private const int NametableMapping = 0x5105;
        private const int FillTile = 0x5106;
        private const int FillPalette = 0x5107;
        private const int PRGRAMBank = 0x5113;
        private const int PRGBanks = 0x5114;
        private const int CHRBanks = 0x5120;
        private const int BackgroundCHRBanks = 0x5128;
        private const int UpperCHRBits = 0x5130;
        private const int SplitControl = 0x5200;
        private const int SplitScroll = 0x5201;
        private const int SplitBank = 0x5202;
        private const int IRQScanline = 0x5203;
        private const int IRQStatus = 0x5204;
        private const int Multiplicand = 0x5205;
        private const int Multiplier = 0x5206;
        private const int ExRAM = 0x5C00;

        //Values of the ExRAM mode
        private const byte ExRAMAsNametable = 0;
        private const byte ExRAMAsAttributes = 1;
        private const byte ExRAMReadWrite = 2;
        private const byte ExRAMReadOnly = 3;

        //Values for each of the four nametables
        private const int VRAM0 = 0;
        private const int VRAM1 = 1;
        private const int FromExRAM = 2;
        private const int Fill = 3;

        /// <summary>
        ///     Creates an MMC5 mapper where every byte is the number of its bank: 8KB each in PRG ROM, and the given size in CHR ROM
        /// </summary>
        private static MMC5 CreateMapper(int chrBankSize = 1, int chrBanks = 256)
        {
            var mapper = new MMC5(TestRom.BuildBanks(64, size: 8), TestRom.BuildBanks(chrBanks, chrBankSize), NametableMirroring.Vertical);
            mapper.WriteByte(PRGRAMProtect1, 2);
            mapper.WriteByte(PRGRAMProtect2, 1);
            return mapper;
        }

        /// <summary>
        ///     Returns the number of the bank in each 8KB window at $8000-$FFFF
        /// </summary>
        private static int[] ReadPRGBanks(MMC5 mapper) => Enumerable.Range(0, 4).Select(i =>
        {
            Assert.AreEqual(mapper.ReadByte(0x8000 + i * 0x2000), mapper.ReadByte(0x9FFF + i * 0x2000));
            return (int)mapper.ReadByte(0x8000 + i * 0x2000);
        }).ToArray();

        /// <summary>
        ///     Returns the number of the bank in each 1KB window at $0000-$1FFF
        /// </summary>
        private static int[] ReadCHRBanks(MMC5 mapper) => Enumerable.Range(0, 8).Select(i =>
        {
            Assert.AreEqual(mapper.ReadByte(i * 0x400), mapper.ReadByte(i * 0x400 + 0x3FF));
            return (int)mapper.ReadByte(i * 0x400);
        }).ToArray();

        [TestMethod]
        public void PowerOn_LastPRGBankIsAtE000() => Assert.AreEqual(63, ReadPRGBanks(CreateMapper())[3]);

        /// <summary>
        ///     Larger banks use the last register of those that they replace. The numbers still count 8KB banks, so their lower
        ///     bits are ignored.
        /// </summary>
        [TestMethod]
        [DataRow(3, new[] { 5, 11, 21, 43 }, DisplayName = "Four of 8KB")]
        [DataRow(2, new[] { 10, 11, 21, 43 }, DisplayName = "16KB and two of 8KB")]
        [DataRow(1, new[] { 10, 11, 42, 43 }, DisplayName = "Two of 16KB")]
        [DataRow(0, new[] { 40, 41, 42, 43 }, DisplayName = "One of 32KB")]
        public void PRGMode_SelectsTheSizeOfTheBanks(int mode, int[] expected)
        {
            var mapper = CreateMapper();
            byte[] banks = [5, 11, 21, 43];
            for (var i = 0; i < 4; i++)
                mapper.WriteByte(PRGBanks + i, (byte)(0x80 | banks[i]));

            mapper.WriteByte(PRGMode, (byte)mode);

            CollectionAssert.AreEqual(expected, ReadPRGBanks(mapper));
        }

        [TestMethod]
        public void PRGRAM_HasEightBanks()
        {
            var mapper = CreateMapper();

            for (var bank = 0; bank < 8; bank++)
            {
                mapper.WriteByte(PRGRAMBank, (byte)bank);
                mapper.WriteByte(0x6000, (byte)(bank + 0x10));
                mapper.WriteByte(0x7FFF, (byte)(bank + 0x20));
            }

            for (var bank = 0; bank < 8; bank++)
            {
                mapper.WriteByte(PRGRAMBank, (byte)bank);
                Assert.AreEqual((byte)(bank + 0x10), mapper.ReadByte(0x6000));
                Assert.AreEqual((byte)(bank + 0x20), mapper.ReadByte(0x7FFF));
            }
        }

        /// <summary>
        ///     Bit 7 of a bank selects between ROM and RAM. Uncharted Waters writes to RAM at one address and reads it at another.
        /// </summary>
        [TestMethod]
        [DataRow(0, 0x8000)]
        [DataRow(1, 0xA000)]
        [DataRow(2, 0xC000)]
        public void PRGBanks_CanBeRAM(int register, int window)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(PRGRAMBank, 3);
            mapper.WriteByte(0x6123, 0x5A);

            mapper.WriteByte(PRGBanks + register, 3);
            Assert.AreEqual(0x5A, mapper.ReadByte(window + 0x123));

            mapper.WriteByte(window + 0x123, 0x77);
            Assert.AreEqual(0x77, mapper.ReadByte(0x6123));

            mapper.WriteByte(PRGBanks + register, 0x83);
            Assert.AreEqual(3, mapper.ReadByte(window + 0x123), "ROM again");
        }

        [TestMethod]
        public void PRGBanks_RAMOf16KB_UsesTwoBanks()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(PRGMode, 1);
            mapper.WriteByte(PRGBanks + 1, 5);

            mapper.WriteByte(0x8000, 0x44);
            mapper.WriteByte(0xA000, 0x55);

            mapper.WriteByte(PRGRAMBank, 4);
            Assert.AreEqual(0x44, mapper.ReadByte(0x6000));
            mapper.WriteByte(PRGRAMBank, 5);
            Assert.AreEqual(0x55, mapper.ReadByte(0x6000));
        }

        /// <summary>
        ///     The vectors have to be there when the console is turned on, so the last bank can't be RAM
        /// </summary>
        [TestMethod]
        public void PRGBanks_LastOneIsAlwaysROM()
        {
            var mapper = CreateMapper();

            mapper.WriteByte(PRGBanks + 3, 7);
            mapper.WriteByte(0xE000, 0x99);

            Assert.AreEqual(7, mapper.ReadByte(0xE000));
        }

        [TestMethod]
        [DataRow(1, 2, false, DisplayName = "Power-on")]
        [DataRow(2, 1, true)]
        [DataRow(2, 2, false)]
        [DataRow(3, 1, false)]
        public void PRGRAM_IsWriteProtectedByTwoRegisters(int protect1, int protect2, bool isWritable)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(PRGBanks, 0);
            mapper.WriteByte(PRGRAMProtect1, (byte)protect1);
            mapper.WriteByte(PRGRAMProtect2, (byte)protect2);

            mapper.WriteByte(0x6000, 0x12);
            mapper.WriteByte(0x8001, 0x34);

            Assert.AreEqual(isWritable ? 0x12 : 0x00, mapper.ReadByte(0x6000));
            Assert.AreEqual(isWritable ? 0x34 : 0x00, mapper.ReadByte(0x8001));
        }

        /// <summary>
        ///     Larger banks use the last register of those that they replace. The numbers count banks of the selected size.
        /// </summary>
        [TestMethod]
        [DataRow(3, new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, DisplayName = "Eight of 1KB")]
        [DataRow(2, new[] { 4, 5, 8, 9, 12, 13, 16, 17 }, DisplayName = "Four of 2KB")]
        [DataRow(1, new[] { 16, 17, 18, 19, 32, 33, 34, 35 }, DisplayName = "Two of 4KB")]
        [DataRow(0, new[] { 64, 65, 66, 67, 68, 69, 70, 71 }, DisplayName = "One of 8KB")]
        public void CHRMode_SelectsTheSizeOfTheBanks(int mode, int[] expected)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(CHRMode, (byte)mode);

            for (var i = 0; i < 8; i++)
                mapper.WriteByte(CHRBanks + i, (byte)(i + 1));

            CollectionAssert.AreEqual(expected, ReadCHRBanks(mapper));
        }

        /// <summary>
        ///     The bank registers only reach 256KB with banks of 1KB. The upper bits are added when a bank is selected.
        /// </summary>
        [TestMethod]
        public void CHRBanks_UpperBitsReachTheRestOfROM()
        {
            var mapper = CreateMapper(chrBankSize: 4);

            mapper.WriteByte(CHRBanks, 8);
            mapper.WriteByte(UpperCHRBits, 3);
            mapper.WriteByte(CHRBanks + 1, 8);

            Assert.AreEqual(8 / 4, mapper.ReadByte(0x0000));
            Assert.AreEqual((0x300 + 8) / 4, mapper.ReadByte(0x0400));
        }

        /// <summary>
        ///     8x16 sprites have their own banks. Outside of a frame, games read from those that they selected last.
        /// </summary>
        [TestMethod]
        public void CHRBanks_OutsideOfAFrame_LastWrittenOnesAreConnected()
        {
            var mapper = CreateMapper();
            void SelectBanks(int register, int count, int firstBank)
            {
                for (var i = 0; i < count; i++)
                    mapper.WriteByte(register + i, (byte)(firstBank + i));
            }

            SelectBanks(CHRBanks, 8, 10);
            SelectBanks(BackgroundCHRBanks, 4, 20);
            CollectionAssert.AreEqual(new[] { 10, 11, 12, 13, 14, 15, 16, 17 }, ReadCHRBanks(mapper), "8x8 sprites");

            mapper.WriteByte(TestScreen.PPUCTRL, TestScreen.TallSprites);
            CollectionAssert.AreEqual(new[] { 20, 21, 22, 23, 20, 21, 22, 23 }, ReadCHRBanks(mapper), "Background");

            SelectBanks(CHRBanks, 8, 10);
            CollectionAssert.AreEqual(new[] { 10, 11, 12, 13, 14, 15, 16, 17 }, ReadCHRBanks(mapper), "Sprites");
        }

        /// <summary>
        ///     Rendering can be disabled at any time, also while the PPU is in the middle of a background tile
        /// </summary>
        [TestMethod]
        public void CHRBanks_RenderingDisabled_LastWrittenOnesAreConnected()
        {
            var mapper = CreateMapper();
            for (var i = 0; i < 4; i++)
                mapper.WriteByte(BackgroundCHRBanks + i, 0x20);
            for (var i = 0; i < 8; i++)
                mapper.WriteByte(CHRBanks + i, 0x10);
            var screen = new TestScreen(mapper);
            screen.Render(control: TestScreen.TallSprites);

            Tick(screen, 50 * 341 + 4);
            Assert.AreEqual(0x20, mapper.ReadByte(0x0000), "Background");
            screen.Write(TestScreen.PPUMASK, 0);

            Assert.AreEqual(0x10, mapper.ReadByte(0x0000));
        }

        /// <summary>
        ///     Each of the four nametables can be connected to any of the four sources
        /// </summary>
        [TestMethod]
        [DataRow(VRAM0, 0x10)]
        [DataRow(VRAM1, 0x11)]
        [DataRow(FromExRAM, 0x12)]
        [DataRow(Fill, 0x13)]
        public void Nametables_CanBeConnectedToEachSource(int source, int expected)
        {
            var mapper = CreateMapper();
            var vram = new byte[0x800];
            vram[0x123] = 0x10;
            vram[0x523] = 0x11;
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            mapper.WriteByte(ExRAM + 0x123, 0x12);
            mapper.WriteByte(FillTile, 0x13);
            mapper.WriteByte(ExRAMMode, ExRAMAsNametable);

            for (var nametable = 0; nametable < 4; nametable++)
            {
                //The others get a source that has another value
                var others = source == VRAM0 ? 0b01010101 : 0;
                mapper.WriteByte(NametableMapping, (byte)(others & ~(3 << nametable * 2) | source << nametable * 2));

                for (var i = 0; i < 4; i++)
                    Assert.AreEqual(i == nametable, mapper.ReadNametable(0x2123 + i * 0x400, vram) == expected, $"{nametable} {i}");
            }
        }

        [TestMethod]
        public void Nametables_WritesReachTheSource()
        {
            var mapper = CreateMapper();
            var vram = new byte[0x800];
            mapper.WriteByte(ExRAMMode, ExRAMAsNametable);
            mapper.WriteByte(NametableMapping, VRAM0 | VRAM1 << 2 | FromExRAM << 4 | Fill << 6);

            for (var i = 0; i < 4; i++)
                mapper.WriteNametable(0x2123 + i * 0x400, (byte)(0x20 + i), vram);

            Assert.AreEqual(0x20, vram[0x123]);
            Assert.AreEqual(0x21, vram[0x523]);
            Assert.AreEqual(0x22, mapper.ReadNametable(0x2923, vram));
            Assert.AreEqual(0x00, mapper.ReadNametable(0x2D23, vram), "Fill mode only has its own tile");
        }

        /// <summary>
        ///     The attributes at the end of a nametable have the palettes of four tiles, which are all the same one here
        /// </summary>
        [TestMethod]
        public void Nametables_FillModeHasOnePalette()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(NametableMapping, Fill);
            mapper.WriteByte(FillTile, 0x13);

            mapper.WriteByte(FillPalette, 2);

            Assert.AreEqual(0x13, mapper.ReadNametable(0x23BF, null));
            Assert.AreEqual(0b10101010, mapper.ReadNametable(0x23C0, null));
            Assert.AreEqual(0b10101010, mapper.ReadNametable(0x23FF, null));
        }

        [TestMethod]
        [DataRow(ExRAMReadWrite)]
        [DataRow(ExRAMReadOnly)]
        public void Nametables_ExRAMUsedByTheCPU_ReadsAsZero(byte mode)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            mapper.WriteByte(ExRAM, 0x12);
            mapper.WriteByte(NametableMapping, FromExRAM);
            mapper.WriteByte(ExRAMMode, mode);

            mapper.WriteNametable(0x2000, 0x34, null);

            Assert.AreEqual(0x00, mapper.ReadNametable(0x2000, null));
            Assert.AreEqual(0x12, mapper.ReadByte(ExRAM));
        }

        /// <summary>
        ///     While the PPU uses ExRAM, the CPU can't read it. It can only write to it during a frame, and writes 0 otherwise.
        /// </summary>
        [TestMethod]
        [DataRow(ExRAMAsNametable, 0x5C, 0x00)]
        [DataRow(ExRAMAsAttributes, 0x5C, 0x00)]
        [DataRow(ExRAMReadWrite, 0x34, 0x34)]
        [DataRow(ExRAMReadOnly, 0x12, 0x12)]
        public void ExRAM_AccessDependsOnMode(byte mode, int expected, int expectedContent)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            mapper.WriteByte(ExRAM, 0x12);
            mapper.WriteByte(ExRAMMode, mode);

            mapper.WriteByte(ExRAM, 0x34);

            Assert.AreEqual((byte)expected, mapper.ReadByte(ExRAM));
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            Assert.AreEqual((byte)expectedContent, mapper.ReadByte(ExRAM));
        }

        [TestMethod]
        [DataRow(ExRAMAsNametable)]
        [DataRow(ExRAMAsAttributes)]
        public void ExRAM_DuringAFrame_CanBeWritten(byte mode)
        {
            var mapper = CreateMapper();
            var screen = new TestScreen(mapper);
            mapper.WriteByte(ExRAMMode, mode);
            screen.Render();
            Tick(screen, 341);

            mapper.WriteByte(ExRAM + 0x3FF, 0x34);

            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            Assert.AreEqual(0x34, mapper.ReadByte(ExRAM + 0x3FF));
        }

        [TestMethod]
        [DataRow(0, 200)]
        [DataRow(7, 6)]
        [DataRow(255, 255)]
        public void Multiplier_HasA16BitResult(int multiplicand, int multiplier)
        {
            var mapper = CreateMapper();

            mapper.WriteByte(Multiplicand, (byte)multiplicand);
            mapper.WriteByte(Multiplier, (byte)multiplier);

            Assert.AreEqual(multiplicand * multiplier, mapper.ReadByte(0x5205) | mapper.ReadByte(0x5206) << 8);
        }

        [TestMethod]
        [DataRow(0x5015, DisplayName = "Sound")]
        [DataRow(PRGMode)]
        [DataRow(IRQScanline)]
        [DataRow(0x5BFF)]
        public void WriteOnlyRegisters_ReadAsOpenBus(int register)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(register, 0xFF);

            Assert.AreEqual((byte)(register >> 8), mapper.ReadByte(register));
        }

        private static void Tick(TestScreen screen, int cycles)
        {
            for (var i = 0; i < cycles; i++)
                screen.PPU.Tick();
        }

        /// <summary>
        ///     Creates a screen that's at the very start of a frame, with rendering enabled
        /// </summary>
        private static TestScreen StartFrame(MMC5 mapper)
        {
            var screen = new TestScreen(mapper);
            screen.Render();
            //Tests are about the scanlines that follow
            mapper.ReadByte(IRQStatus);
            return screen;
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(100)]
        [DataRow(239)]
        public void IRQ_IsSignaledAtTheStartOfTheScanline(int scanline)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(IRQScanline, (byte)scanline);
            mapper.WriteByte(IRQStatus, 0x80);
            var screen = StartFrame(mapper);

            Tick(screen, scanline * 341 + 2);
            Assert.IsFalse(mapper.IRQ, "Before");
            Tick(screen, 1);
            Assert.IsTrue(mapper.IRQ, "After");

            Assert.AreEqual(0b11000000, mapper.ReadByte(IRQStatus));
            Assert.IsFalse(mapper.IRQ, "Acknowledged by reading the status");
            Assert.AreEqual(0b01000000, mapper.ReadByte(IRQStatus));
        }

        /// <summary>
        ///     The scanline is noticed even if it doesn't interrupt the CPU
        /// </summary>
        [TestMethod]
        public void IRQ_WhileDisabled_IsPending()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(IRQScanline, 10);
            var screen = StartFrame(mapper);

            Tick(screen, 20 * 341);
            Assert.IsFalse(mapper.IRQ);

            mapper.WriteByte(IRQStatus, 0x80);
            Assert.IsTrue(mapper.IRQ);
            mapper.WriteByte(IRQStatus, 0x00);
            Assert.IsFalse(mapper.IRQ);
        }

        [TestMethod]
        public void IRQ_NotAcknowledged_IsClearedByTheNextFrame()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(IRQScanline, 10);
            mapper.WriteByte(IRQStatus, 0x80);
            var screen = StartFrame(mapper);

            Tick(screen, 262 * 341);
            Assert.IsTrue(mapper.IRQ);
            Tick(screen, 3);
            Assert.IsFalse(mapper.IRQ);
        }

        [TestMethod]
        public void IRQ_Scanline0_IsNeverSignaled()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(IRQScanline, 0);
            mapper.WriteByte(IRQStatus, 0x80);
            var screen = StartFrame(mapper);

            Tick(screen, 262 * 341);

            Assert.IsFalse(mapper.IRQ);
        }

        /// <summary>
        ///     The count starts over with each frame
        /// </summary>
        [TestMethod]
        public void IRQ_IsSignaledOnceEveryFrame()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(IRQScanline, 50);
            mapper.WriteByte(IRQStatus, 0x80);
            var screen = StartFrame(mapper);

            for (var frame = 0; frame < 3; frame++)
            {
                Tick(screen, 50 * 341 + 3);
                Assert.IsTrue(mapper.IRQ, $"Frame {frame}");
                mapper.ReadByte(IRQStatus);
                screen.RunFrame();
                Assert.IsFalse(mapper.IRQ, $"Rest of frame {frame}");
            }
        }

        private static bool IsInFrame(MMC5 mapper) => (mapper.ReadByte(IRQStatus) & 0x40) != 0;

        [TestMethod]
        public void InFrame_IsSetWhileThePictureIsDrawn()
        {
            var mapper = CreateMapper();
            var screen = StartFrame(mapper);

            Tick(screen, 2);
            Assert.IsFalse(IsInFrame(mapper), "Before the first scanline");
            Tick(screen, 1);
            Assert.IsTrue(IsInFrame(mapper), "First scanline");
            Tick(screen, 239 * 341 + 330);
            Assert.IsTrue(IsInFrame(mapper), "Last scanline");
            Tick(screen, 12);
            Assert.IsFalse(IsInFrame(mapper), "Scanline after that");
        }

        [TestMethod]
        public void InFrame_RenderingDisabled_IsCleared()
        {
            var mapper = CreateMapper();
            var screen = StartFrame(mapper);
            Tick(screen, 50 * 341);

            screen.Write(TestScreen.PPUMASK, 0);

            Assert.IsFalse(IsInFrame(mapper));
        }

        /// <summary>
        ///     Reading the NMI vector means that the picture is done
        /// </summary>
        [TestMethod]
        [DataRow(0xFFFA)]
        [DataRow(0xFFFB)]
        public void InFrame_NMIVectorRead_IsClearedAlongWithTheIRQ(int vector)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(IRQScanline, 10);
            mapper.WriteByte(IRQStatus, 0x80);
            var screen = StartFrame(mapper);
            Tick(screen, 50 * 341);
            Assert.IsTrue(mapper.IRQ);

            mapper.ReadByte(vector);

            Assert.IsFalse(mapper.IRQ);
            Assert.IsFalse(IsInFrame(mapper));
        }

        /// <summary>
        ///     Finds the pixels in a tile that aren't the backdrop. All rows of the tile have to be the same.
        /// </summary>
        /// <returns>Position and color of each pixel</returns>
        private static (int X, int Color)[] VisiblePixels(TestScreen screen, int column, int row)
        {
            var pixels = screen.Pixels(column * 8, row * 8);
            for (var y = 1; y < 8; y++)
                CollectionAssert.AreEqual(pixels, screen.Pixels(column * 8, row * 8 + y), $"Row {y}");

            return pixels.Select((color, x) => (X: x, Color: (int)color)).Where(pixel => pixel.Color != TestScreen.Backdrop).ToArray();
        }

        /// <summary>
        ///     The bank number is also the pattern of the tiles, so bank $01 has a line on the right edge, and $80 on the left
        /// </summary>
        [TestMethod]
        [DataRow(TestScreen.TallSprites, 7, DisplayName = "8x16 sprites have their own banks")]
        [DataRow((byte)0, 0, DisplayName = "8x8 sprites share them with the background")]
        public void Screen_BackgroundBanks(byte control, int expectedBackground)
        {
            var mapper = CreateMapper();
            for (var i = 0; i < 8; i++)
                mapper.WriteByte(CHRBanks + i, 0x80);
            for (var i = 0; i < 4; i++)
                mapper.WriteByte(BackgroundCHRBanks + i, 0x01);
            var screen = new TestScreen(mapper);
            screen.SetSprite(0, 10 * 8 + 3, 5 * 8 - 1, 0);

            screen.Render(control: control);

            CollectionAssert.AreEqual(new[] { (expectedBackground, 0x03) }, VisiblePixels(screen, 20, 5), "Background");
            CollectionAssert.Contains(VisiblePixels(screen, 10, 5), (3, 0x13), "Sprite");
            CollectionAssert.AreEqual(new[] { (expectedBackground, 0x03) }, VisiblePixels(screen, 0, 5), "First tile");
        }

        /// <summary>
        ///     Every tile can have its own palette and any 4KB bank, instead of sharing the palette with three others
        /// </summary>
        [TestMethod]
        public void Screen_ExtendedAttributes()
        {
            var mapper = CreateMapper(chrBankSize: 4);
            var screen = new TestScreen(mapper);
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            mapper.WriteByte(ExRAM + 5 * 32 + 0, 1 << 6 | 0x01);
            mapper.WriteByte(ExRAM + 5 * 32 + 10, 2 << 6 | 0x01);
            mapper.WriteByte(ExRAM + 5 * 32 + 11, 3 << 6 | 0x20);
            mapper.WriteByte(ExRAMMode, ExRAMAsAttributes);
            for (var i = 0; i < 8; i++)
                mapper.WriteByte(CHRBanks + i, 0x10);
            screen.SetSprite(0, 20 * 8, 5 * 8 - 1, 0);

            screen.Render();

            CollectionAssert.AreEqual(new[] { (7, 0x07) }, VisiblePixels(screen, 0, 5));
            CollectionAssert.AreEqual(new[] { (7, 0x0B) }, VisiblePixels(screen, 10, 5));
            CollectionAssert.AreEqual(new[] { (2, 0x0F) }, VisiblePixels(screen, 11, 5));
            CollectionAssert.AreEqual(new (int, int)[] { }, VisiblePixels(screen, 12, 5));
            //Bank $10 of 1KB is number 4 here
            CollectionAssert.AreEqual(new[] { (5, 0x13) }, VisiblePixels(screen, 20, 5), "Sprites use the normal banks");
        }

        /// <summary>
        ///     The upper bits of the bank are the same for all tiles, and have an effect right away. It doesn't matter which pattern
        ///     table the background uses.
        /// </summary>
        [TestMethod]
        [DataRow((byte)0)]
        [DataRow(TestScreen.BackgroundFromTable1)]
        public void Screen_ExtendedAttributes_UpperBits(byte control)
        {
            var mapper = CreateMapper(chrBankSize: 4);
            var screen = new TestScreen(mapper);
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            mapper.WriteByte(ExRAM + 5 * 32 + 10, 0x01);
            mapper.WriteByte(ExRAMMode, ExRAMAsAttributes);

            mapper.WriteByte(UpperCHRBits, 2);
            screen.Render(control: control);

            CollectionAssert.AreEqual(new[] { (0, 0x03), (7, 0x03) }, VisiblePixels(screen, 10, 5));
        }

        /// <summary>
        ///     Creates a mapper where the pattern of each tile is its own number, and ExRAM has a different one on each row
        /// </summary>
        private static MMC5 CreateSplitMapper()
        {
            var chrRom = new byte[0x4000];
            for (var i = 0; i < 0x1000; i++)
                chrRom[0x3000 + i] = (byte)(i / 16);

            var mapper = new MMC5(new byte[0x8000], chrRom, NametableMirroring.Vertical);
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            for (var i = 0; i < 0x3C0; i++)
                mapper.WriteByte(ExRAM + i, (byte)(1 << i / 32 % 8));
            for (var i = 0; i < 0x40; i++)
                mapper.WriteByte(ExRAM + 0x3C0 + i, 0b11_10_01_00);
            mapper.WriteByte(ExRAMMode, ExRAMAsNametable);
            mapper.WriteByte(SplitBank, 3);
            return mapper;
        }

        /// <summary>
        ///     Part of the screen shows ExRAM instead, which has its own bank and isn't affected by scrolling. Bandit Kings of
        ///     Ancient China uses it for its ending.
        /// </summary>
        [TestMethod]
        [DataRow(0x80 | 5, 0, 5, (byte)0, DisplayName = "Left side")]
        [DataRow(0xC0 | 20, 20, 32, (byte)0, DisplayName = "Right side")]
        [DataRow(0x80 | 5, 0, 5, (byte)48, DisplayName = "The rest is scrolled")]
        [DataRow(0x00 | 5, 0, 0, (byte)0, DisplayName = "Disabled")]
        public void Screen_Split(int control, int firstColumn, int endColumn, byte scroll)
        {
            var mapper = CreateSplitMapper();
            var screen = new TestScreen(mapper);
            mapper.WriteByte(SplitControl, (byte)control);

            screen.Render(scrollX: scroll, scrollY: scroll);

            for (var column = 0; column < 32; column++)
            {
                for (var row = 1; row < 30; row++)
                {
                    var isSplit = column >= firstColumn && column < endColumn;
                    var palette = column / 2 % 2 + row / 2 % 2 * 2;
                    (int, int)[] expected = isSplit ? [(7 - row % 8, palette * 4 + 3)] : [];

                    CollectionAssert.AreEqual(expected, VisiblePixels(screen, column, row), $"Column {column}, row {row}");
                }
            }
        }

        /// <summary>
        ///     The split has its own vertical scroll position, and continues at the top after row 29
        /// </summary>
        [TestMethod]
        [DataRow(16, 1, 3)]
        [DataRow(16, 27, 29)]
        [DataRow(16, 28, 0)]
        [DataRow(16, 29, 1)]
        [DataRow(232, 1, 0)]
        [DataRow(248, 5, 4, DisplayName = "Starts in the attributes, then continues at the top")]
        public void Screen_Split_HasItsOwnScrollPosition(int scroll, int row, int expectedRow)
        {
            var mapper = CreateSplitMapper();
            var screen = new TestScreen(mapper);
            mapper.WriteByte(SplitControl, 0x80 | 5);
            mapper.WriteByte(SplitScroll, (byte)scroll);

            screen.Render();

            for (var column = 0; column < 5; column++)
                Assert.AreEqual(7 - expectedRow % 8, VisiblePixels(screen, column, row).Single().X, $"Column {column}");
        }

        /// <summary>
        ///     The rest of the screen can have extended attributes, but the split always uses its own bank and normal attributes
        /// </summary>
        [TestMethod]
        public void Screen_Split_AlongWithExtendedAttributes()
        {
            var mapper = CreateSplitMapper();
            var screen = new TestScreen(mapper);
            mapper.WriteByte(ExRAMMode, ExRAMReadWrite);
            mapper.WriteByte(ExRAM + 6 * 32 + 10, 1 << 6 | 0x03);
            mapper.WriteByte(ExRAMMode, ExRAMAsAttributes);
            screen.SetBackground(0, 10, 6, 0x80);
            mapper.WriteByte(SplitControl, 0x80 | 5);

            screen.Render();

            CollectionAssert.AreEqual(new[] { (1, 0x0F) }, VisiblePixels(screen, 2, 6), "Split");
            CollectionAssert.AreEqual(new[] { (0, 0x07) }, VisiblePixels(screen, 10, 6), "Extended attributes");
        }

        /// <summary>
        ///     The split needs ExRAM, so it's off while that's used for something else
        /// </summary>
        [TestMethod]
        [DataRow(ExRAMAsAttributes, true)]
        [DataRow(ExRAMReadWrite, false)]
        public void Screen_Split_DependsOnExRAMMode(byte mode, bool isVisible)
        {
            var mapper = CreateSplitMapper();
            var screen = new TestScreen(mapper);
            mapper.WriteByte(SplitControl, 0x80 | 5);
            mapper.WriteByte(ExRAMMode, mode);

            screen.Render();

            Assert.AreEqual(isVisible, VisiblePixels(screen, 2, 5).Length > 0);
        }
    }
}
