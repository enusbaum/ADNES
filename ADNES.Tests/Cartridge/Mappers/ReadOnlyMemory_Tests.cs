using System;
using ADNES.Cartridge;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for writing to ROM, which has no effect. Games do this, for example by clearing all of the memory that
    ///     the PPU can address, or by writing to $8000-$FFFF to switch banks.
    /// </summary>
    [TestClass]
    public class ReadOnlyMemory_Tests
    {
        private const byte RomValue = 0x55;

        /// <summary>
        ///     Loads a cartridge where every byte of ROM is the same value
        /// </summary>
        private static NESCartridge Load(int mapper, byte chrBanks)
        {
            var rom = TestRom.Build(mapper, prgBanks: 2, chrBanks);
            Array.Fill(rom, RomValue, 16, rom.Length - 16);
            return new NESCartridge(rom);
        }

        [TestMethod]
        [DataRow(0, DisplayName = "NROM")]
        [DataRow(1, DisplayName = "MMC1")]
        [DataRow(2, DisplayName = "UxROM")]
        [DataRow(3, DisplayName = "CNROM")]
        public void CHRROM_Write_IsIgnored(int mapperNumber)
        {
            var mapper = Load(mapperNumber, chrBanks: 1).MemoryMapper;

            foreach (var address in new[] { 0x0000, 0x0FFF, 0x1000, 0x1FFF })
            {
                mapper.WriteByte(address, 0xAA);

                Assert.AreEqual(RomValue, mapper.ReadByte(address), $"${address:X4}");
            }
        }

        [TestMethod]
        [DataRow(0, DisplayName = "NROM")]
        [DataRow(1, DisplayName = "MMC1")]
        [DataRow(2, DisplayName = "UxROM")]
        [DataRow(3, DisplayName = "CNROM")]
        public void CHRRAM_Write_IsStored(int mapperNumber)
        {
            //A cartridge without CHR ROM has CHR RAM instead
            var mapper = Load(mapperNumber, chrBanks: 0).MemoryMapper;

            foreach (var address in new[] { 0x0000, 0x0FFF, 0x1000, 0x1FFF })
            {
                mapper.WriteByte(address, 0xAA);

                Assert.AreEqual((byte)0xAA, mapper.ReadByte(address), $"${address:X4}");
            }
        }

        [TestMethod]
        [DataRow(0, DisplayName = "NROM")]
        [DataRow(1, DisplayName = "MMC1")]
        [DataRow(2, DisplayName = "UxROM")]
        [DataRow(3, DisplayName = "CNROM")]
        public void PRGROM_Write_IsIgnored(int mapperNumber)
        {
            var mapper = Load(mapperNumber, chrBanks: 1).MemoryMapper;

            foreach (var address in new[] { 0x8000, 0xBFFF, 0xC000, 0xFFFF })
            {
                mapper.WriteByte(address, 0x00);

                Assert.AreEqual(RomValue, mapper.ReadByte(address), $"${address:X4}");
            }
        }
    }
}
