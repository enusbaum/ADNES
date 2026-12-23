using System.Collections.Generic;
using ADNES.Cartridge;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for passing on accesses of the PPU registers, which every mapper has to do
    /// </summary>
    [TestClass]
    public class Interceptor_Tests
    {
        public static IEnumerable<object[]> Mappers => [[0], [1], [2], [3]];

        [TestMethod]
        [DynamicData(nameof(Mappers))]
        public void Read_IsPassedOn(int mapperNumber)
        {
            var mapper = CreateMapper(mapperNumber);
            mapper.RegisterReadInterceptor(offset => (byte)(offset & 0xFF | 0x80), 0x2000);
            mapper.RegisterReadInterceptor(offset => (byte)(offset & 0xFF | 0x40), 0x3F0E, 0x3F0F);
            mapper.RegisterReadInterceptor(_ => 0x55, 0x3FFF);

            Assert.AreEqual(0x80, mapper.ReadByte(0x2000));
            Assert.AreEqual(0x4E, mapper.ReadByte(0x3F0E));
            Assert.AreEqual(0x4F, mapper.ReadByte(0x3F0F));
            Assert.AreEqual(0x55, mapper.ReadByte(0x3FFF));
            Assert.AreEqual(0x00, mapper.ReadByte(0x2001));
        }

        [TestMethod]
        [DynamicData(nameof(Mappers))]
        public void Write_IsPassedOn(int mapperNumber)
        {
            var mapper = CreateMapper(mapperNumber);
            var log = new List<string>();
            foreach (var offset in new[] { 0x2000, 0x3FFF, 0x4014 })
                mapper.RegisterWriteInterceptor((o, value) => log.Add($"{o:X4} {value:X2}"), offset);
            mapper.RegisterWriteInterceptor((o, value) => log.Add($"{o:X4} {value:X2}"), 0x2006, 0x2007);

            foreach (var offset in new[] { 0x1FFF, 0x2000, 0x2001, 0x2006, 0x2007, 0x3FFF, 0x4013, 0x4014, 0x4015, 0x8000 })
                mapper.WriteByte(offset, (byte)offset);

            CollectionAssert.AreEqual(new[] { "2000 00", "2006 06", "2007 07", "3FFF FF", "4014 14" }, log);
        }

        private static ADNES.Cartridge.Mappers.IMapper CreateMapper(int mapperNumber) =>
            new NESCartridge(TestRom.Build(mapperNumber, prgBanks: 2, chrBanks: 1)).MemoryMapper;
    }
}
