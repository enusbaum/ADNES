using System;
using ADNES.Cartridge;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge
{
    /// <summary>
    ///     Unit Tests for loading iNES ROMs
    ///     https://wiki.nesdev.com/w/index.php/INES
    /// </summary>
    [TestClass]
    public class NESCartridge_Tests
    {
        [TestMethod]
        [DynamicData(nameof(TestRom.Mappers), typeof(TestRom))]
        public void LoadROM_NoCHRBanks_Provides8KOfWritableCHRRAM(int mapper)
        {
            var cartridge = new NESCartridge(TestRom.Build(mapper, prgBanks: 2, chrBanks: 0));

            cartridge.MemoryMapper.WriteByte(0x0000, 0x12);
            cartridge.MemoryMapper.WriteByte(0x1FFF, 0x34);

            Assert.AreEqual(0x12, cartridge.MemoryMapper.ReadByte(0x0000));
            Assert.AreEqual(0x34, cartridge.MemoryMapper.ReadByte(0x1FFF));
        }

        [TestMethod]
        public void LoadROM_WithCHRBanks_LoadsCHRFromAfterPRG()
        {
            var rom = TestRom.Build(mapper: 0, prgBanks: 1, chrBanks: 1);
            rom[16 + 0x4000] = 0x56;
            rom[^1] = 0x78;

            var cartridge = new NESCartridge(rom);

            Assert.AreEqual(0x56, cartridge.MemoryMapper.ReadByte(0x0000));
            Assert.AreEqual(0x78, cartridge.MemoryMapper.ReadByte(0x1FFF));
        }

        [TestMethod]
        [DataRow(0, typeof(NROM))]
        [DataRow(1, typeof(MMC1))]
        [DataRow(2, typeof(UxROM))]
        [DataRow(3, typeof(CNROM))]
        [DataRow(4, typeof(MMC3))]
        [DataRow(5, typeof(MMC5))]
        [DataRow(7, typeof(AxROM))]
        [DataRow(9, typeof(MMC2))]
        [DataRow(66, typeof(GxROM))]
        public void LoadROM_SelectsMapper(int mapper, Type expected) =>
            Assert.IsInstanceOfType(new NESCartridge(TestRom.Build(mapper, prgBanks: 1, chrBanks: 1)).MemoryMapper, expected);

        /// <summary>
        ///     The upper half of the mapper number is in byte 7
        /// </summary>
        [TestMethod]
        [DataRow(6)]
        [DataRow(0x10)]
        [DataRow(0x32)]
        public void LoadROM_UnsupportedMapper_Throws(int mapper)
        {
            var exception = Assert.ThrowsException<Exception>(() => new NESCartridge(TestRom.Build(mapper, prgBanks: 1, chrBanks: 1)));

            StringAssert.Contains(exception.Message, mapper.ToString());
        }

        [TestMethod]
        public void LoadROM_NotAnINESFile_Throws()
        {
            var rom = TestRom.Build(mapper: 0, prgBanks: 1, chrBanks: 1);
            rom[3] = 0x00;

            Assert.ThrowsException<Exception>(() => new NESCartridge(rom));
        }

        [TestMethod]
        [DataRow(0, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(0, 0x01, nameof(NametableMirroring.Vertical))]
        [DataRow(1, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(1, 0x01, nameof(NametableMirroring.Vertical))]
        [DataRow(2, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(2, 0x01, nameof(NametableMirroring.Vertical))]
        [DataRow(3, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(3, 0x01, nameof(NametableMirroring.Vertical))]
        [DataRow(4, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(4, 0x01, nameof(NametableMirroring.Vertical))]
        [DataRow(4, 0x08, nameof(NametableMirroring.FourScreen))]
        [DataRow(4, 0x09, nameof(NametableMirroring.FourScreen), DisplayName = "Four screens, the other flag has no meaning then")]
        [DataRow(9, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(9, 0x01, nameof(NametableMirroring.Vertical))]
        [DataRow(66, 0x00, nameof(NametableMirroring.Horizontal))]
        [DataRow(66, 0x01, nameof(NametableMirroring.Vertical))]
        public void LoadROM_SelectsMirroring(int mapper, int flag, string expected)
        {
            var rom = TestRom.Build(mapper, prgBanks: 1, chrBanks: 1);
            rom[6] |= (byte)flag;

            Assert.AreEqual(expected, new NESCartridge(rom).MemoryMapper.NametableMirroring.ToString());
        }

        /// <summary>
        ///     Some ROMs have 512 bytes between the header and PRG ROM, which were used by devices to copy cartridges
        /// </summary>
        [TestMethod]
        public void LoadROM_WithTrainer_SkipsIt()
        {
            var rom = TestRom.Build(mapper: 0, prgBanks: 1, chrBanks: 1);
            rom[6] |= 0x04;
            var romWithTrainer = new byte[rom.Length + 512];
            Array.Copy(rom, 0, romWithTrainer, 0, 16);
            Array.Fill(romWithTrainer, (byte)0xEE, 16, 512);
            romWithTrainer[16 + 512] = 0x12;
            romWithTrainer[16 + 512 + 0x4000] = 0x34;

            var mapper = new NESCartridge(romWithTrainer).MemoryMapper;

            Assert.AreEqual(0x12, mapper.ReadByte(0x8000));
            Assert.AreEqual(0x34, mapper.ReadByte(0x0000));
        }

        /// <summary>
        ///     Some tools from the 1990s wrote text to the end of the header before it had a purpose, which changes the mapper
        ///     number if byte 7 is used
        ///
        ///     https://www.nesdev.org/wiki/INES#Variant_comparison
        /// </summary>
        [TestMethod]
        [DataRow(7, "DiskDude!", DisplayName = "DiskDude!")]
        [DataRow(7, "\u00100000000", DisplayName = "Only the last bytes show that it's text")]
        [DataRow(7, "demiforce", DisplayName = "demiforce")]
        public void LoadROM_TextInHeader_IsIgnored(int position, string text)
        {
            var rom = TestRom.Build(mapper: 2, prgBanks: 2, chrBanks: 0);
            for (var i = 0; i < text.Length; i++)
                rom[position + i] = (byte)text[i];

            Assert.IsInstanceOfType(new NESCartridge(rom).MemoryMapper, typeof(UxROM));
        }

        /// <summary>
        ///     The newer NES 2.0 format does use those bytes. Bits 2-3 of byte 7 identify it.
        /// </summary>
        [TestMethod]
        public void LoadROM_NES20_UsesUpperHalfOfMapperNumber()
        {
            var rom = TestRom.Build(mapper: 0x32, prgBanks: 1, chrBanks: 1);
            rom[7] |= 0x08;
            rom[15] = 0x01;

            Assert.ThrowsException<Exception>(() => new NESCartridge(rom));
        }
    }
}
