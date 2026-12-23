using System.Linq;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Tests.PPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 9 (MMC2)
    ///     https://www.nesdev.org/wiki/MMC2
    /// </summary>
    [TestClass]
    public class MMC2_Tests
    {
        //Registers
        private const int PRGBank = 0xA000;
        private const int LowerBankFD = 0xB000;
        private const int LowerBankFE = 0xC000;
        private const int UpperBankFD = 0xD000;
        private const int UpperBankFE = 0xE000;
        private const int Mirroring = 0xF000;

        //Rows of the tiles that switch the banks
        private const int LowerTileFD = 0x0FD8;
        private const int LowerTileFE = 0x0FE8;
        private const int UpperTileFD = 0x1FD8;
        private const int UpperTileFE = 0x1FE8;

        /// <summary>
        ///     Creates an MMC2 mapper where every byte is the number of its bank: 8KB each in PRG ROM and 4KB in CHR ROM. Each
        ///     of the four CHR registers has a different bank selected.
        /// </summary>
        private static MMC2 CreateMapper()
        {
            var mapper = new MMC2(TestRom.BuildBanks(16, size: 8), TestRom.BuildBanks(32, size: 4), NametableMirroring.Vertical);
            mapper.WriteByte(LowerBankFD, 10);
            mapper.WriteByte(LowerBankFE, 11);
            mapper.WriteByte(UpperBankFD, 20);
            mapper.WriteByte(UpperBankFE, 21);
            return mapper;
        }

        [TestMethod]
        public void PRGBanks_FirstIsSwitchable_LastThreeAreFixed()
        {
            var mapper = CreateMapper();

            mapper.WriteByte(PRGBank, 5);

            var banks = Enumerable.Range(0, 8).Select(i => (int)mapper.ReadByte(0x8000 + i * 0x1000)).ToArray();
            CollectionAssert.AreEqual(new[] { 5, 5, 13, 13, 14, 14, 15, 15 }, banks);
        }

        /// <summary>
        ///     The register only has 4 bits
        /// </summary>
        [TestMethod]
        public void PRGBank_IgnoresTheUpperBits()
        {
            var mapper = CreateMapper();

            mapper.WriteByte(0xAFFF, 0xF3);

            Assert.AreEqual(3, mapper.ReadByte(0x8000));
        }

        /// <summary>
        ///     Each half of CHR has two banks. Which one is connected depends on the tile that the PPU has read last.
        /// </summary>
        [TestMethod]
        [DataRow(LowerTileFD, 0x0000, 10)]
        [DataRow(LowerTileFE, 0x0000, 11)]
        [DataRow(UpperTileFD, 0x1000, 20)]
        [DataRow(UpperTileFE, 0x1000, 21)]
        public void ReadingTile_SwitchesBank(int tile, int window, int expected)
        {
            var mapper = CreateMapper();
            //Start with the other bank
            mapper.ReadByte(tile ^ 0x0030);
            Assert.AreNotEqual((byte)expected, mapper.ReadByte(window));

            mapper.ReadByte(tile);

            Assert.AreEqual((byte)expected, mapper.ReadByte(window));
            Assert.AreEqual((byte)expected, mapper.ReadByte(window + 0xFFF));
        }

        [TestMethod]
        public void ReadingTile_DoesNotAffectTheOtherHalf()
        {
            var mapper = CreateMapper();
            mapper.ReadByte(LowerTileFD);
            mapper.ReadByte(UpperTileFE);

            Assert.AreEqual(10, mapper.ReadByte(0x0000));
            Assert.AreEqual(21, mapper.ReadByte(0x1000));
        }

        /// <summary>
        ///     The tile itself still comes from the previous bank
        /// </summary>
        [TestMethod]
        public void ReadingTile_SwitchesAfterTheRead()
        {
            var mapper = CreateMapper();
            mapper.ReadByte(UpperTileFD);

            Assert.AreEqual(20, mapper.ReadByte(UpperTileFE));
            Assert.AreEqual(21, mapper.ReadByte(UpperTileFE));
        }

        /// <summary>
        ///     The upper table switches on every row of the tile, but only on the second half of its pattern. The lower one does
        ///     so on just the first row, so sprites can be closer to each other.
        /// </summary>
        [TestMethod]
        [DataRow(0x0FE7, LowerTileFD, 10)]
        [DataRow(0x0FE8, LowerTileFD, 11)]
        [DataRow(0x0FE9, LowerTileFD, 10)]
        [DataRow(0x0FD7, LowerTileFE, 11)]
        [DataRow(0x0FD8, LowerTileFE, 10)]
        [DataRow(0x0FD9, LowerTileFE, 11)]
        [DataRow(0x1FE7, UpperTileFD, 20)]
        [DataRow(0x1FE8, UpperTileFD, 21)]
        [DataRow(0x1FEF, UpperTileFD, 21)]
        [DataRow(0x1FF0, UpperTileFD, 20)]
        [DataRow(0x1FD7, UpperTileFE, 21)]
        [DataRow(0x1FD8, UpperTileFE, 20)]
        [DataRow(0x1FDF, UpperTileFE, 20)]
        [DataRow(0x1FE0, UpperTileFE, 21)]
        public void ReadingTile_OnlySwitchesOnSomeRows(int address, int previousTile, int expected)
        {
            var mapper = CreateMapper();
            mapper.ReadByte(previousTile);

            mapper.ReadByte(address);

            Assert.AreEqual((byte)expected, mapper.ReadByte(address & 0x1000));
        }

        [TestMethod]
        public void BankSelect_OfTheConnectedBank_HasAnEffectRightAway()
        {
            var mapper = CreateMapper();
            mapper.ReadByte(LowerTileFE);

            mapper.WriteByte(LowerBankFE, 0xFF);

            Assert.AreEqual(31, mapper.ReadByte(0x0000));
        }

        [TestMethod]
        public void Mirroring_IsSwitchable()
        {
            var mapper = CreateMapper();

            mapper.WriteByte(Mirroring, 1);
            Assert.AreEqual(NametableMirroring.Horizontal, mapper.NametableMirroring);

            mapper.WriteByte(Mirroring, 0);
            Assert.AreEqual(NametableMirroring.Vertical, mapper.NametableMirroring);
        }

        /// <summary>
        ///     Draws a scanline with a real PPU. In bank 1 every tile has a line on its right edge, in bank 0 there's nothing.
        /// </summary>
        [TestMethod]
        public void Background_TilesAfterFEComeFromTheOtherBank()
        {
            var mapper = CreateMapper();
            mapper.WriteByte(UpperBankFD, 0);
            mapper.WriteByte(UpperBankFE, 1);
            var screen = new TestScreen(mapper);
            screen.SetBackground(nametable: 0, column: 10, row: 2, tile: 0xFE);
            screen.SetBackground(nametable: 0, column: 13, row: 2, tile: 0xFD);

            screen.Render(control: TestScreen.BackgroundFromTable1);

            for (var y = 16; y < 24; y++)
            {
                var columns = Enumerable.Range(1, 31).Where(column => screen.Pixel(column * 8 + 7, y) != TestScreen.Backdrop);
                CollectionAssert.AreEqual(new[] { 11, 12, 13 }, columns.ToArray(), $"Scanline {y}");
            }
        }
    }
}
