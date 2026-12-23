using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 3 (CNROM)
    ///     https://wiki.nesdev.com/w/index.php/CNROM
    /// </summary>
    [TestClass]
    public class CNROM_Tests
    {
        /// <summary>
        ///     Creates a CNROM mapper where the first and last byte of each 8KB CHR bank is the bank number
        /// </summary>
        private static CNROM CreateMapper(int chrBanks)
        {
            var chrRom = new byte[chrBanks * 0x2000];
            for (var bank = 0; bank < chrBanks; bank++)
            {
                chrRom[bank * 0x2000] = (byte)bank;
                chrRom[bank * 0x2000 + 0x1FFF] = (byte)bank;
            }

            return new CNROM(new byte[0x8000], chrRom, false, NametableMirroring.Vertical);
        }

        [TestMethod]
        [DataRow(0x8000)]
        [DataRow(0xFFFF)]
        public void BankSelect_SwitchesCHRBank(int offset)
        {
            var mapper = CreateMapper(chrBanks: 4);

            mapper.WriteByte(offset, 3);

            Assert.AreEqual(3, mapper.ReadByte(0x0000));
            Assert.AreEqual(3, mapper.ReadByte(0x1FFF));
        }

        [TestMethod]
        public void BankSelect_BeyondCHRSize_WrapsToAvailableBanks()
        {
            var mapper = CreateMapper(chrBanks: 2);

            mapper.WriteByte(0x8000, 3);

            Assert.AreEqual(1, mapper.ReadByte(0x0000));
            Assert.AreEqual(1, mapper.ReadByte(0x1FFF));
        }

        /// <summary>
        ///     Real cartridges have up to 4 banks, but some made since then have more
        /// </summary>
        [TestMethod]
        [DataRow(8, 7)]
        [DataRow(256, 255)]
        public void BankSelect_UsesEveryBit(int chrBanks, int bank)
        {
            var mapper = CreateMapper(chrBanks);

            mapper.WriteByte(0x8000, (byte)bank);

            Assert.AreEqual((byte)bank, mapper.ReadByte(0x0000));
        }

        [TestMethod]
        [DataRow(1, 0x11, 0x11, DisplayName = "16KB is mirrored")]
        [DataRow(2, 0x11, 0x22, DisplayName = "32KB")]
        public void PRGROM_FillsBothHalves(int prgBanks, int expected8000, int expectedC000)
        {
            var prgRom = new byte[prgBanks * 0x4000];
            prgRom[^0x4000] = 0x22;
            prgRom[^1] = 0x33;
            prgRom[0] = 0x11;

            var mapper = new CNROM(prgRom, new byte[0x2000], false, NametableMirroring.Vertical);

            Assert.AreEqual(expected8000, mapper.ReadByte(0x8000));
            Assert.AreEqual(expectedC000, mapper.ReadByte(0xC000));
            Assert.AreEqual(0x33, mapper.ReadByte(0xFFFF));
        }
    }
}
