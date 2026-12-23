using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ADNES.Tests.PPU.TestScreen;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for reading registers, or bits of them, that aren't connected to anything
    ///     https://www.nesdev.org/wiki/Open_bus_behavior#PPU_open_bus
    /// </summary>
    [TestClass]
    public class OpenBus_Tests
    {
        private const int CyclesPerSecond = 341 * 262 * 60;

        [TestMethod]
        [DataRow(PPUCTRL)]
        [DataRow(PPUMASK)]
        [DataRow(OAMADDR)]
        [DataRow(PPUSCROLL)]
        [DataRow(PPUADDR)]
        public void WriteOnlyRegister_ReturnsLastValueWrittenToAnyRegister(int register)
        {
            var screen = new TestScreen();

            screen.Write(OAMADDR, 0xA5);
            Assert.AreEqual(0xA5, screen.Read(register));

            screen.Write(register, 0x5A);
            Assert.AreEqual(0x5A, screen.Read(PPUMASK));
        }

        [TestMethod]
        public void PPUSTATUS_WriteOnlyChangesTheBus()
        {
            var screen = new TestScreen();
            var status = screen.Read(PPUSTATUS) & 0xE0;

            screen.Write(PPUSTATUS, 0xA5);

            Assert.AreEqual(0xA5, screen.Read(PPUCTRL));
            Assert.AreEqual(status & 0x60 | 0x05, screen.Read(PPUSTATUS));
        }

        [TestMethod]
        public void PPUSTATUS_OnlyTheTop3BitsAreConnected()
        {
            var screen = new TestScreen();
            screen.Read(PPUSTATUS);

            screen.Write(OAMADDR, 0xFF);
            Assert.AreEqual(0x1F, screen.Read(PPUSTATUS));

            //The ones that are connected replace what was there
            Assert.AreEqual(0x1F, screen.Read(OAMADDR));
        }

        [TestMethod]
        public void OAMDATA_ReadReplacesEveryBit()
        {
            var screen = new TestScreen();
            screen.SetSprite(0, x: 0, y: 0x5A, tile: 0);

            screen.Write(OAMADDR, 0x00);
            screen.Read(OAMDATA);

            Assert.AreEqual(0x5A, screen.Read(PPUCTRL));
        }

        [TestMethod]
        public void PPUDATA_PaletteOnlyHas6Bits()
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x3F06, 0x15);
            screen.SetVRAMAddress(0x3F06);

            screen.Write(OAMADDR, 0xC0);

            Assert.AreEqual(0xD5, screen.Read(PPUDATA));
            Assert.AreEqual(0xD5, screen.Read(PPUCTRL));
        }

        [TestMethod]
        public void PPUDATA_ReadReplacesEveryBit()
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x2000, 0x5A);
            screen.SetVRAMAddress(0x2000);
            screen.Read(PPUDATA);

            screen.Write(OAMADDR, 0xFF);
            screen.Read(PPUDATA);

            Assert.AreEqual(0x5A, screen.Read(PPUCTRL));
        }

        /// <summary>
        ///     The bus only holds a value for a while, which is about 600 milliseconds
        /// </summary>
        [TestMethod]
        public void Value_FadesWithinASecond()
        {
            var screen = new TestScreen();

            screen.Write(OAMADDR, 0xFF);

            Tick(screen, CyclesPerSecond / 2);
            Assert.AreEqual(0xFF, screen.Read(PPUCTRL));
            Tick(screen, CyclesPerSecond / 2);
            Assert.AreEqual(0x00, screen.Read(PPUCTRL));
        }

        /// <summary>
        ///     Reading a value that's fading doesn't renew it, but bits that are connected to something are
        /// </summary>
        [TestMethod]
        public void Value_EachBitFadesOnItsOwn()
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x3F06, 0x3F);
            screen.SetVRAMAddress(0x3F06);

            screen.Write(OAMADDR, 0xFF);
            Tick(screen, CyclesPerSecond / 2);
            Assert.AreEqual(0xFF, screen.Read(PPUDATA));
            Tick(screen, CyclesPerSecond / 2);

            Assert.AreEqual(0x3F, screen.Read(PPUCTRL));
        }

        private static void Tick(TestScreen screen, int cycles)
        {
            for (var i = 0; i < cycles; i++)
                screen.PPU.Tick();
        }
    }
}
