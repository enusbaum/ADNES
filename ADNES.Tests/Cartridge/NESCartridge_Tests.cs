using ADNES.Cartridge;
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
        [DataRow(0, DisplayName = "NROM")]
        [DataRow(1, DisplayName = "MMC1")]
        [DataRow(2, DisplayName = "UxROM")]
        [DataRow(3, DisplayName = "CNROM")]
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
    }
}
