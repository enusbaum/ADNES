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

        [TestMethod]
        [DynamicData(nameof(TestRom.Mappers), typeof(TestRom))]
        public void WriteThenRead_IsIgnoredAndReturnsOpenBus(int mapperNumber)
        {
            var mapper = CreateMapper(mapperNumber);

            //The MMC5 does have something there
            var last = mapperNumber == 5 ? 0x4FFF : 0x5FFF;

            foreach (var offset in new[] { 0x4020, last })
            {
                mapper.WriteByte(offset, 0x5A);

                Assert.AreEqual((byte)(offset >> 8), mapper.ReadByte(offset), $"${offset:X4}");
            }
        }
    }
}
