using ADNES.Cartridge;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.CPU;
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
        ///     Creates an MMC1 mapper where the first and last byte of each 16KB PRG bank, and the first byte of each 4KB CHR
        ///     bank, are the bank number
        ///
        ///     The mapper is reset the way games do on startup, which selects PRG mode 3 (last bank fixed at $C000)
        /// </summary>
        private static MMC1 CreateMapper(int prgBanks, int chr4KBanks, bool useChrRam = false)
        {
            var prgRom = new byte[prgBanks * 0x4000];
            for (var bank = 0; bank < prgBanks; bank++)
                prgRom[bank * 0x4000] = prgRom[bank * 0x4000 + 0x3FFF] = (byte)bank;

            var chr = new byte[chr4KBanks * 0x1000];
            for (var bank = 0; bank < chr4KBanks; bank++)
                chr[bank * 0x1000] = (byte)bank;

            var mapper = new MMC1(prgBanks, chr, prgRom, useChrRam, true);
            mapper.WriteByte(0x8000, 0x80);
            return mapper;
        }

        /// <summary>
        ///     Writes a 5-bit value to an internal register one bit at a time
        /// </summary>
        private static void WriteRegister(MMC1 mapper, int register, byte value)
        {
            for (var bit = 0; bit < 5; bit++)
                mapper.WriteByte(register, (byte)((value >> bit) & 1));
        }

        [TestMethod]
        public void PRGRAM_LoadedFromCartridge_IsEnabledAtPowerOn()
        {
            var mapper = new NESCartridge(TestRom.Build(mapper: 1, prgBanks: 2, chrBanks: 1)).MemoryMapper;

            mapper.WriteByte(0x6000, 0x12);
            mapper.WriteByte(0x7FFF, 0x34);

            Assert.AreEqual(0x12, mapper.ReadByte(0x6000));
            Assert.AreEqual(0x34, mapper.ReadByte(0x7FFF));
        }

        [TestMethod]
        public void PRGRAM_WhileDisabled_IgnoresWritesAndReadsOpenBus()
        {
            var mapper = CreateMapper(prgBanks: 2, chr4KBanks: 2);
            mapper.WriteByte(0x6000, 0x12);

            //Bit 4 of the PRG register disables PRG RAM
            WriteRegister(mapper, PRGBank, 0x10);
            mapper.WriteByte(0x6000, 0x34);
            Assert.AreEqual(0x60, mapper.ReadByte(0x6000));

            //The others select a bank
            WriteRegister(mapper, PRGBank, 0x0F);
            Assert.AreEqual(0x12, mapper.ReadByte(0x6000));
        }

        [TestMethod]
        public void PowerOn_WithoutMapperReset_LastBankIsFixedAtC000()
        {
            var prgRom = new byte[8 * 0x4000];
            prgRom[7 * 0x4000] = 7;
            var chrRom = new byte[0x8000];
            chrRom[2 * 0x1000] = 2;
            var mapper = new MMC1(8, chrRom, prgRom, false, true);

            Assert.AreEqual(7, mapper.ReadByte(0xC000));

            WriteRegister(mapper, CHRBank0, 2);

            Assert.AreEqual(7, mapper.ReadByte(0xC000));
            Assert.AreEqual(2, mapper.ReadByte(0x0000));
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(3, 3)]
        [DataRow(7, 7)]
        [DataRow(0x0D, 5, DisplayName = "Bank beyond ROM size wraps")]
        public void PRGFixedLastMode_SwitchesBankAt8000(int bank, int expected)
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 32);

            WriteRegister(mapper, PRGBank, (byte)bank);

            Assert.AreEqual(expected, mapper.ReadByte(0x8000));
            Assert.AreEqual(expected, mapper.ReadByte(0xBFFF));
            Assert.AreEqual(7, mapper.ReadByte(0xC000));
            Assert.AreEqual(7, mapper.ReadByte(0xFFFF));
        }

        [TestMethod]
        public void PRGFixedFirstMode_SwitchesBankAtC000()
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 32);

            WriteRegister(mapper, Control, PRGFixedFirst_CHR8K);
            WriteRegister(mapper, PRGBank, 5);

            Assert.AreEqual(0, mapper.ReadByte(0x8000));
            Assert.AreEqual(5, mapper.ReadByte(0xC000));
        }

        [TestMethod]
        [DataRow(0, 0, 1)]
        [DataRow(2, 2, 3)]
        [DataRow(3, 2, 3, DisplayName = "Low bit of the bank number is ignored")]
        [DataRow(6, 6, 7)]
        public void PRG32KMode_SwitchesBothBanksTogether(int bank, int expected8000, int expectedC000)
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 32);

            WriteRegister(mapper, Control, PRG32K_CHR8K);
            WriteRegister(mapper, PRGBank, (byte)bank);

            Assert.AreEqual(expected8000, mapper.ReadByte(0x8000));
            Assert.AreEqual(expectedC000, mapper.ReadByte(0xC000));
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
        [DataRow(0, 0, 1)]
        [DataRow(2, 2, 3)]
        [DataRow(3, 2, 3, DisplayName = "Low bit of the bank number is ignored")]
        [DataRow(30, 30, 31)]
        public void CHR8KMode_SwitchesBothBanksTogether(int bank, int expected0000, int expected1000)
        {
            var mapper = CreateMapper(prgBanks: 2, chr4KBanks: 32);

            WriteRegister(mapper, Control, PRGFixedLast_CHR8K);
            WriteRegister(mapper, CHRBank0, (byte)bank);

            Assert.AreEqual(expected0000, mapper.ReadByte(0x0000));
            Assert.AreEqual(expected1000, mapper.ReadByte(0x1000));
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

        /// <summary>
        ///     Instructions that change a value write it twice in a row, and the MMC1 ignores the second one
        ///
        ///     https://www.nesdev.org/wiki/MMC1#Consecutive-cycle_writes
        /// </summary>
        [TestMethod]
        [DataRow(0x8000)]
        [DataRow(0xFFFF)]
        public void ConsecutiveWrite_IsIgnored(int offset)
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 2);

            for (var bit = 0; bit < 5; bit++)
            {
                //Only the address of the last write selects the register
                var writeOffset = bit == 4 ? PRGBank : offset;
                var value = (5 >> bit) & 1;
                mapper.WriteByte(writeOffset, (byte)value);
                mapper.WriteConsecutiveByte(writeOffset, (byte)(value ^ 1));
            }

            Assert.AreEqual(5, mapper.ReadByte(0x8000));
        }

        /// <summary>
        ///     Shinsenden relies on this
        /// </summary>
        [TestMethod]
        public void ConsecutiveWrite_StillResets()
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 2);
            mapper.WriteByte(PRGBank, 1);
            mapper.WriteConsecutiveByte(PRGBank, 0x80);

            //The bit written before the reset is gone
            WriteRegister(mapper, PRGBank, 4);

            Assert.AreEqual(4, mapper.ReadByte(0x8000));
        }

        [TestMethod]
        public void ConsecutiveWrite_ToPRGRAM_IsStored()
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 2);

            mapper.WriteByte(0x6000, 0x11);
            mapper.WriteConsecutiveByte(0x6000, 0x12);

            Assert.AreEqual(0x12, mapper.ReadByte(0x6000));
        }

        /// <summary>
        ///     Bill &amp; Ted's Excellent Adventure resets the mapper with an INC of a ROM address that contains $FF. That writes
        ///     $FF, which resets it, and then $00, which has to be ignored.
        /// </summary>
        [TestMethod]
        public void INC_OfROM_ResetsMapper()
        {
            var prgRom = new byte[8 * 0x4000];
            for (var bank = 0; bank < 8; bank++)
                prgRom[bank * 0x4000] = (byte)bank;
            //The program is in the last bank: INC $C010
            new byte[] { 0xEE, 0x10, 0xC0 }.CopyTo(prgRom, 7 * 0x4000 + 1);
            prgRom[7 * 0x4000 + 0x10] = 0xFF;
            var mapper = new MMC1(8, new byte[0x2000], prgRom, true, true);
            mapper.WriteByte(PRGBank, 1);

            new Core(mapper) { PC = 0xC001 }.Tick();
            WriteRegister(mapper, PRGBank, 4);

            Assert.AreEqual(4, mapper.ReadByte(0x8000));
            Assert.AreEqual(7, mapper.ReadByte(0xC000));
        }

        /// <summary>
        ///     The PRG bank register only reaches 256KB. Cartridges with 512KB, such as Dragon Warrior III and IV, select
        ///     which half it's for with bit 4 of the CHR bank. They don't need it for CHR because they only have 8KB of RAM.
        ///
        ///     https://www.nesdev.org/wiki/SxROM#SUROM
        /// </summary>
        [TestMethod]
        [DataRow(PRGFixedLast_CHR8K, 0x00, 5, 15)]
        [DataRow(PRGFixedLast_CHR8K, 0x10, 21, 31)]
        [DataRow(PRGFixedFirst_CHR8K, 0x00, 0, 5)]
        [DataRow(PRGFixedFirst_CHR8K, 0x10, 16, 21)]
        [DataRow(PRG32K_CHR8K, 0x00, 4, 5)]
        [DataRow(PRG32K_CHR8K, 0x10, 20, 21)]
        public void PRG512K_CHRBankSelectsHalf(byte control, int chrBank, int expected8000, int expectedC000)
        {
            var mapper = CreateMapper(prgBanks: 32, chr4KBanks: 2, useChrRam: true);

            WriteRegister(mapper, Control, control);
            WriteRegister(mapper, PRGBank, 5);
            WriteRegister(mapper, CHRBank0, (byte)chrBank);

            Assert.AreEqual(expected8000, mapper.ReadByte(0x8000));
            Assert.AreEqual(expectedC000, mapper.ReadByte(0xC000));
        }

        [TestMethod]
        public void PRG256K_CHRBankDoesNotAffectPRG()
        {
            var mapper = CreateMapper(prgBanks: 16, chr4KBanks: 32);

            WriteRegister(mapper, PRGBank, 5);
            WriteRegister(mapper, CHRBank0, 0x10);

            Assert.AreEqual(5, mapper.ReadByte(0x8000));
            Assert.AreEqual(15, mapper.ReadByte(0xC000));
        }

        /// <summary>
        ///     Anywhere in each 8KB range works
        /// </summary>
        [TestMethod]
        [DataRow(0x8000, 0xA000, 0xC000, 0xE000)]
        [DataRow(0x9FFF, 0xBFFF, 0xDFFF, 0xFFFF)]
        public void Registers_AreSelectedByAddressOfLastWrite(int control, int chrBank0, int chrBank1, int prgBank)
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 8);

            //The CHR banks aren't next to each other, which is only possible after the write to the control register
            WriteRegister(mapper, control, PRGFixedLast_CHR4K);
            WriteRegister(mapper, chrBank0, 2);
            WriteRegister(mapper, chrBank1, 5);
            WriteRegister(mapper, prgBank, 4);

            Assert.AreEqual(2, mapper.ReadByte(0x0000));
            Assert.AreEqual(5, mapper.ReadByte(0x1000));
            Assert.AreEqual(4, mapper.ReadByte(0x8000));
        }

        [TestMethod]
        [DataRow(0, nameof(NametableMirroring.SingleLower))]
        [DataRow(1, nameof(NametableMirroring.SingleUpper))]
        [DataRow(2, nameof(NametableMirroring.Vertical))]
        [DataRow(3, nameof(NametableMirroring.Horizontal))]
        public void Control_SelectsMirroring(int value, string expected)
        {
            var mapper = CreateMapper(prgBanks: 2, chr4KBanks: 2);
            WriteRegister(mapper, Control, (byte)(value ^ 1));

            WriteRegister(mapper, Control, (byte)value);

            Assert.AreEqual(expected, mapper.NametableMirroring.ToString());
        }

        /// <summary>
        ///     A reset fixes the last PRG bank at $C000 and forgets the bits written so far, but keeps everything else
        /// </summary>
        [TestMethod]
        public void Reset_OnlyChangesPRGMode()
        {
            var mapper = CreateMapper(prgBanks: 8, chr4KBanks: 8);
            WriteRegister(mapper, Control, 0b10010); //Vertical mirroring, 32K PRG, 4K CHR
            WriteRegister(mapper, CHRBank0, 2);
            WriteRegister(mapper, CHRBank1, 5);
            WriteRegister(mapper, PRGBank, 4);
            Assert.AreEqual(5, mapper.ReadByte(0xC000));

            mapper.WriteByte(0x8000, 1);
            mapper.WriteByte(0x8000, 0x80);

            Assert.AreEqual(4, mapper.ReadByte(0x8000));
            Assert.AreEqual(7, mapper.ReadByte(0xC000));
            Assert.AreEqual(2, mapper.ReadByte(0x0000));
            Assert.AreEqual(5, mapper.ReadByte(0x1000));
            Assert.AreEqual(NametableMirroring.Vertical, mapper.NametableMirroring);
            WriteRegister(mapper, PRGBank, 6);
            Assert.AreEqual(6, mapper.ReadByte(0x8000));
        }

        [TestMethod]
        public void CHRRAM_WritesGoToTheSelectedBank()
        {
            var mapper = CreateMapper(prgBanks: 2, chr4KBanks: 2, useChrRam: true);
            WriteRegister(mapper, Control, PRGFixedLast_CHR4K);
            WriteRegister(mapper, CHRBank0, 1);
            WriteRegister(mapper, CHRBank1, 0);

            mapper.WriteByte(0x0123, 0x11);
            mapper.WriteByte(0x1123, 0x22);

            Assert.AreEqual(0x11, mapper.ReadByte(0x0123));
            Assert.AreEqual(0x22, mapper.ReadByte(0x1123));
            WriteRegister(mapper, CHRBank0, 0);
            Assert.AreEqual(0x22, mapper.ReadByte(0x0123));
        }
    }
}
