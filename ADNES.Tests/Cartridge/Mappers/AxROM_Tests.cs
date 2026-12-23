using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 7 (AxROM)
    ///     https://www.nesdev.org/wiki/AxROM
    /// </summary>
    [TestClass]
    public class AxROM_Tests
    {
        /// <summary>
        ///     Creates an AxROM mapper where every byte of PRG ROM is the number of its 32KB bank
        /// </summary>
        private static AxROM CreateMapper(int prgBanks) => new(TestRom.BuildBanks(prgBanks, size: 32), null);

        private static void AssertBank(int expected, AxROM mapper)
        {
            foreach (var offset in new[] { 0x8000, 0x9FFF, 0xA000, 0xC000, 0xE000, 0xFFFF })
                Assert.AreEqual((byte)expected, mapper.ReadByte(offset), $"${offset:X4}");
        }

        [TestMethod]
        public void PowerOn_FirstBankAndLowerNametable()
        {
            var mapper = CreateMapper(prgBanks: 8);

            AssertBank(0, mapper);
            Assert.AreEqual(NametableMirroring.SingleLower, mapper.NametableMirroring);
        }

        [TestMethod]
        [DataRow(0x8000)]
        [DataRow(0xFFFF)]
        public void BankSelect_SwitchesAllOfPRGROM(int offset)
        {
            var mapper = CreateMapper(prgBanks: 8);

            mapper.WriteByte(offset, 5);

            AssertBank(5, mapper);
        }

        [TestMethod]
        public void BankSelect_BeyondROMSize_WrapsToAvailableBanks()
        {
            var mapper = CreateMapper(prgBanks: 4);

            mapper.WriteByte(0x8000, 6);

            AssertBank(2, mapper);
        }

        /// <summary>
        ///     Nintendo's cartridges have up to 8 banks, but some others have 16. The upper bits don't select a bank.
        /// </summary>
        [TestMethod]
        [DataRow(0x0F, 15)]
        [DataRow(0xF3, 3)]
        public void BankSelect_UsesOnlyTheLowerBits(int value, int expected)
        {
            var mapper = CreateMapper(prgBanks: 32);

            mapper.WriteByte(0x8000, (byte)value);

            AssertBank(expected, mapper);
        }

        /// <summary>
        ///     All four nametables are the same one, and bit 4 selects which half of VRAM that is
        /// </summary>
        [TestMethod]
        public void BankSelect_Bit4SelectsNametable()
        {
            var mapper = CreateMapper(prgBanks: 8);

            mapper.WriteByte(0x8000, 0x13);
            Assert.AreEqual(NametableMirroring.SingleUpper, mapper.NametableMirroring);
            AssertBank(3, mapper);

            mapper.WriteByte(0x8000, 0x03);
            Assert.AreEqual(NametableMirroring.SingleLower, mapper.NametableMirroring);
            AssertBank(3, mapper);
        }
    }
}
