using ADNES.Cartridge;
using ADNES.Cartridge.Mappers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for the 8KB of PRG RAM at $6000-$7FFF
    ///
    ///     The iNES header of most ROMs doesn't say whether the cartridge has PRG RAM. The format says to assume that it does.
    ///
    ///     More Info: https://www.nesdev.org/wiki/INES#Flags_8
    /// </summary>
    [TestClass]
    public class PRGRAM_Tests
    {
        private static IMapper CreateMapper(int mapperNumber)
        {
            var mapper = new NESCartridge(TestRom.Build(mapperNumber, prgBanks: 2, chrBanks: 1)).MemoryMapper;

            //On the MMC5 it's write-protected at first, the others don't have these registers
            mapper.WriteByte(0x5102, 2);
            mapper.WriteByte(0x5103, 1);
            return mapper;
        }

        [TestMethod]
        [DynamicData(nameof(TestRom.Mappers), typeof(TestRom))]
        public void EveryAddress_KeepsWhatWasWritten(int mapperNumber)
        {
            var mapper = CreateMapper(mapperNumber);

            //251 is a prime number, so no two addresses that could be mixed up get the same value
            for (var offset = 0x6000; offset <= 0x7FFF; offset++)
                mapper.WriteByte(offset, (byte)(offset % 251));

            for (var offset = 0x6000; offset <= 0x7FFF; offset++)
                Assert.AreEqual((byte)(offset % 251), mapper.ReadByte(offset), $"${offset:X4}");
        }

        [TestMethod]
        [DynamicData(nameof(TestRom.Mappers), typeof(TestRom))]
        public void PowerOn_IsEmpty(int mapperNumber)
        {
            var mapper = CreateMapper(mapperNumber);

            Assert.AreEqual(0x00, mapper.ReadByte(0x6000));
            Assert.AreEqual(0x00, mapper.ReadByte(0x7FFF));
        }
    }
}
