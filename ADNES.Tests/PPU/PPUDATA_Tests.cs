using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ADNES.Tests.PPU.TestScreen;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for accessing PPU memory through PPUDATA ($2007)
    ///     https://www.nesdev.org/wiki/PPU_registers#PPUDATA_-_VRAM_data_($2007_read/write)
    /// </summary>
    [TestClass]
    public class PPUDATA_Tests
    {
        /// <summary>
        ///     Each read returns what the previous one fetched
        /// </summary>
        [TestMethod]
        [DataRow(0x0123, DisplayName = "Pattern table")]
        [DataRow(0x2123, DisplayName = "Nametable")]
        public void Read_IsDelayedByOneRead(int address)
        {
            var screen = new TestScreen();
            screen.WriteVRAM(address, 0x11, 0x22);

            screen.SetVRAMAddress(address);
            screen.Read(PPUDATA);

            Assert.AreEqual(0x11, screen.Read(PPUDATA));
            Assert.AreEqual(0x22, screen.Read(PPUDATA));
        }

        [TestMethod]
        [DataRow(0x3F00, 0x00, 0x01)]
        [DataRow(0x3F06, 0x06, 0x07)]
        [DataRow(0x3F3E, 0x1E, 0x1F, DisplayName = "Mirror")]
        public void Read_Palette_IsNotDelayed(int address, int expected, int expectedNext)
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x2000, 0x55);
            screen.SetVRAMAddress(0x2000);
            screen.Read(PPUDATA);

            //A delayed read would return the $55
            screen.SetVRAMAddress(address);

            Assert.AreEqual((byte)expected, screen.Read(PPUDATA));
            Assert.AreEqual((byte)expectedNext, screen.Read(PPUDATA));
        }

        /// <summary>
        ///     The palettes hide the end of the last nametable, which is what the next delayed read returns
        /// </summary>
        [TestMethod]
        public void Read_Palette_FetchesNametableBehindIt()
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x2F06, 0x99);

            screen.SetVRAMAddress(0x3F06);
            screen.Read(PPUDATA);
            screen.SetVRAMAddress(0x2000);

            Assert.AreEqual(0x99, screen.Read(PPUDATA));
        }

        [TestMethod]
        public void Read_Palette_InGreyscale_OnlyReturnsBrightness()
        {
            var screen = new TestScreen();
            screen.WriteVRAM(0x3F06, 0x2C);

            screen.Write(PPUMASK, Greyscale);
            screen.SetVRAMAddress(0x3F06);

            Assert.AreEqual(0x20, screen.Read(PPUDATA));
        }

        [TestMethod]
        [DataRow(0, 1)]
        [DataRow((int)IncrementBy32, 32)]
        public void Address_IncrementIsSelectedByPPUCTRL(int control, int increment)
        {
            var screen = new TestScreen();

            screen.Write(PPUCTRL, (byte)control);
            screen.WriteVRAM(0x2000, 0x11, 0x22);
            screen.Write(PPUCTRL, 0);
            screen.SetVRAMAddress(0x2000 + increment);
            screen.Read(PPUDATA);
            Assert.AreEqual(0x22, screen.Read(PPUDATA));

            //Reads do the same
            screen.Write(PPUCTRL, (byte)control);
            screen.SetVRAMAddress(0x2000);
            screen.Read(PPUDATA);
            Assert.AreEqual(0x11, screen.Read(PPUDATA));
            Assert.AreEqual(0x22, screen.Read(PPUDATA));
        }
    }
}
