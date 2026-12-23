using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 66 (GxROM)
    ///     https://www.nesdev.org/wiki/GxROM
    /// </summary>
    [TestClass]
    public class GxROM_Tests
    {
        /// <summary>
        ///     Creates a GxROM mapper where every byte is the number of its bank: 32KB each in PRG ROM and 8KB in CHR ROM
        /// </summary>
        private static GxROM CreateMapper(int prgBanks, int chrBanks) =>
            new(TestRom.BuildBanks(prgBanks, size: 32), TestRom.BuildBanks(chrBanks, size: 8), NametableMirroring.Vertical);

        private static void AssertBanks(int expectedPRG, int expectedCHR, GxROM mapper)
        {
            foreach (var offset in new[] { 0x8000, 0x9FFF, 0xC000, 0xFFFF })
                Assert.AreEqual((byte)expectedPRG, mapper.ReadByte(offset), $"${offset:X4}");

            foreach (var offset in new[] { 0x0000, 0x0FFF, 0x1000, 0x1FFF })
                Assert.AreEqual((byte)expectedCHR, mapper.ReadByte(offset), $"${offset:X4}");
        }

        [TestMethod]
        public void PowerOn_FirstBanks() => AssertBanks(0, 0, CreateMapper(prgBanks: 4, chrBanks: 4));

        [TestMethod]
        [DataRow(0x8000, 0x12, 1, 2)]
        [DataRow(0xFFFF, 0x31, 3, 1)]
        public void BankSelect_SwitchesPRGAndCHR(int offset, int value, int expectedPRG, int expectedCHR)
        {
            var mapper = CreateMapper(prgBanks: 4, chrBanks: 4);

            mapper.WriteByte(offset, (byte)value);

            AssertBanks(expectedPRG, expectedCHR, mapper);
        }

        /// <summary>
        ///     Super Mario Bros. + Duck Hunt only has 2 PRG banks, so the upper bit of the bank number isn't connected
        /// </summary>
        [TestMethod]
        public void BankSelect_BeyondROMSize_WrapsToAvailableBanks()
        {
            var mapper = CreateMapper(prgBanks: 2, chrBanks: 2);

            mapper.WriteByte(0x8000, 0x33);

            AssertBanks(1, 1, mapper);
        }

        /// <summary>
        ///     Nintendo's cartridges have up to 4 banks of each, but there's room for 16 in the register
        /// </summary>
        [TestMethod]
        public void BankSelect_UsesEveryBit()
        {
            var mapper = CreateMapper(prgBanks: 16, chrBanks: 16);

            mapper.WriteByte(0x8000, 0xC9);

            AssertBanks(0xC, 0x9, mapper);
        }
    }
}
