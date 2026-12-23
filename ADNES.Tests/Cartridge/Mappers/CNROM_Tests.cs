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
    }
}
