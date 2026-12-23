using ADNES.Cartridge.Mappers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 1 (MMC1)
    ///     https://wiki.nesdev.com/w/index.php/MMC1
    /// </summary>
    [TestClass]
    public class MMC1_Tests
    {
        //Internal register addresses
        private const int Control = 0x8000;
        private const int CHRBank0 = 0xA000;
        private const int CHRBank1 = 0xC000;
        private const int PRGBank = 0xE000;

        //Control register values: bits 2-3 are the PRG mode, bit 4 is the CHR mode
        private const byte PRG32K_CHR8K = 0b00000;
        private const byte PRGFixedFirst_CHR8K = 0b01000;
        private const byte PRGFixedLast_CHR8K = 0b01100;
        private const byte PRGFixedLast_CHR4K = 0b11100;

        /// <summary>
        ///     Creates an MMC1 mapper where the first byte of each 16KB PRG bank and each 4KB CHR bank is the bank number
        /// </summary>
        private static MMC1 CreateMapper(int prgBanks, int chr4KBanks, bool useChrRam = false)
        {
            var prgRom = new byte[prgBanks * 0x4000];
            for (var bank = 0; bank < prgBanks; bank++)
                prgRom[bank * 0x4000] = (byte)bank;

            var chr = new byte[chr4KBanks * 0x1000];
            for (var bank = 0; bank < chr4KBanks; bank++)
                chr[bank * 0x1000] = (byte)bank;

            return new MMC1(prgBanks, chr, prgRom, useChrRam, true);
        }

        /// <summary>
        ///     Resets the shift register, then writes a 5-bit value to an internal register one bit at a time
        /// </summary>
        private static void WriteRegister(MMC1 mapper, int register, byte value)
        {
            mapper.WriteByte(0x8000, 0x80);
            for (var bit = 0; bit < 5; bit++)
                mapper.WriteByte(register, (byte)((value >> bit) & 1));
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(3, 3)]
        [DataRow(7, 7)]
        [DataRow(0x0D, 5, DisplayName = "Bank beyond ROM size wraps")]
        public void PRGFixedLastMode_SwitchesBankAt8000(int bank, int expected)
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 32);

            //The reset in WriteRegister selects this PRG mode
            WriteRegister(mapper, PRGBank, (byte)bank);

            Assert.AreEqual(expected, mapper.ReadByte(0x8000));
            Assert.AreEqual(7, mapper.ReadByte(0xC000));
        }

        [TestMethod]
        [DataRow(2, 3, 2, 3)]
        [DataRow(9, 10, 1, 2, DisplayName = "Banks beyond CHR size wrap")]
        public void CHR4KMode_SwitchesBanksIndependently(int bank0, int bank1, int expected0, int expected1)
        {
            var mapper = CreateMapper(prgBanks: 2, chr4KBanks: 8);

            WriteRegister(mapper, Control, PRGFixedLast_CHR4K);
            WriteRegister(mapper, CHRBank0, (byte)bank0);
            WriteRegister(mapper, CHRBank1, (byte)bank1);

            Assert.AreEqual(expected0, mapper.ReadByte(0x0000));
            Assert.AreEqual(expected1, mapper.ReadByte(0x1000));
        }

        [TestMethod]
        public void CHR8KMode_WithCHRRAM_IgnoresUnusedBankBits()
        {
            //SNROM boards have 8KB of CHR RAM and use CHR bank bit 4 for something other than CHR
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 2, useChrRam: true);

            WriteRegister(mapper, CHRBank0, 0x10);
            mapper.WriteByte(0x0000, 0x12);
            mapper.WriteByte(0x1FFF, 0x34);

            Assert.AreEqual(0x12, mapper.ReadByte(0x0000));
            Assert.AreEqual(0x34, mapper.ReadByte(0x1FFF));
        }
    }
}
