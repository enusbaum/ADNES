using System.Collections.Generic;
using ADNES.Cartridge;
using ADNES.Cartridge.Mappers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for cartridge addresses that have nothing connected to them
    ///
    ///     Games do access these, so they must be harmless: writes are ignored, and reads return the byte that is still
    ///     on the bus, which is the upper half of the address the CPU just read from the instruction
    ///
    ///     More Info: https://www.nesdev.org/wiki/Open_bus_behavior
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
        public void WriteThenRead_IsIgnoredAndReturnsOpenBus(int mapperNumber, int offset)
        {
            var mapper = CreateMapper(mapperNumber);

            mapper.WriteByte(offset, 0x5A);

            Assert.AreEqual((byte)(offset >> 8), mapper.ReadByte(offset));
        }
    }
}
