using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 2 (UxROM)
    ///     https://wiki.nesdev.com/w/index.php/UxROM
    /// </summary>
    [TestClass]
    public class UxROM_Tests
    {
        /// <summary>
        ///     Creates a UxROM mapper where the first and last byte of each 16KB PRG bank is the bank number
        /// </summary>
        private static UxROM CreateMapper(int prgBanks)
        {
            var prgRom = new byte[prgBanks * 0x4000];
            for (var bank = 0; bank < prgBanks; bank++)
            {
                prgRom[bank * 0x4000] = (byte)bank;
                prgRom[bank * 0x4000 + 0x3FFF] = (byte)bank;
            }

            return new UxROM(prgRom, prgBanks, new byte[0x2000], true, NametableMirroring.Vertical);
        }

        [TestMethod]
        public void PowerOn_FirstBankAt8000_LastBankAtC000()
        {
            var mapper = CreateMapper(prgBanks: 8);

            Assert.AreEqual(0, mapper.ReadByte(0x8000));
            Assert.AreEqual(0, mapper.ReadByte(0xBFFF));
            Assert.AreEqual(7, mapper.ReadByte(0xC000));
            Assert.AreEqual(7, mapper.ReadByte(0xFFFF));
        }

        [TestMethod]
        [DataRow(0x8000)]
        [DataRow(0xBFFF)]
        [DataRow(0xC000)]
        [DataRow(0xFFFF)]
        public void BankSelect_AnywhereInPRGRange_SwitchesOnlyTheBankAt8000(int offset)
        {
            var mapper = CreateMapper(prgBanks: 8);

            mapper.WriteByte(offset, 5);

            Assert.AreEqual(5, mapper.ReadByte(0x8000));
            Assert.AreEqual(5, mapper.ReadByte(0xBFFF));
            Assert.AreEqual(7, mapper.ReadByte(0xC000));
            Assert.AreEqual(7, mapper.ReadByte(0xFFFF));
        }

        [TestMethod]
        public void BankSelect_BeyondROMSize_WrapsToAvailableBanks()
        {
            var mapper = CreateMapper(prgBanks: 8);

            mapper.WriteByte(0x8000, 0x0D);

            Assert.AreEqual(5, mapper.ReadByte(0x8000));
        }

        /// <summary>
        ///     Real cartridges have up to 16 banks, but some made since then have more
        /// </summary>
        [TestMethod]
        [DataRow(32, 31)]
        [DataRow(255, 254)]
        public void BankSelect_UsesEveryBit(int prgBanks, int bank)
        {
            var mapper = CreateMapper(prgBanks);

            mapper.WriteByte(0x8000, (byte)bank);

            Assert.AreEqual((byte)bank, mapper.ReadByte(0x8000));
        }
    }
}
