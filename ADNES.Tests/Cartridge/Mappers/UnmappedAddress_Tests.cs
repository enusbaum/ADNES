using System.Collections.Generic;
using ADNES.Cartridge;
using ADNES.Cartridge.Mappers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for cartridge addresses that have nothing connected to them
    ///
    ///     Games do access these, so they must be harmless: reads return 0 and writes are ignored
    /// </summary>
    [TestClass]
    public class UnmappedAddress_Tests
    {
        private static IMapper CreateMapper(int mapper) => new NESCartridge(TestRom.Build(mapper, prgBanks: 2, chrBanks: 1)).MemoryMapper;

        private static IEnumerable<object[]> UnmappedAddresses()
        {
            for (var mapper = 0; mapper <= 3; mapper++)
            {
                yield return [mapper, 0x4020];
                yield return [mapper, 0x5FFF];

                //MMC1 is the only supported mapper with PRG RAM
                if (mapper == 1) continue;

                yield return [mapper, 0x6000];
                yield return [mapper, 0x7FFF];
            }
        }

        [TestMethod]
        [DynamicData(nameof(UnmappedAddresses), DynamicDataSourceType.Method)]
        public void WriteThenRead_IsIgnoredAndReturns0(int mapperNumber, int offset)
        {
            var mapper = CreateMapper(mapperNumber);

            mapper.WriteByte(offset, 0x5A);

            Assert.AreEqual(0x00, mapper.ReadByte(offset));
        }
    }
}
