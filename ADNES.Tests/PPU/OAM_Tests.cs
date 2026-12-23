using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ADNES.Tests.PPU.TestScreen;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for accessing Object Attribute Memory, which holds the sprites
    ///     https://www.nesdev.org/wiki/PPU_registers#OAMADDR_-_Sprite_RAM_address_($2003_write)
    /// </summary>
    [TestClass]
    public class OAM_Tests
    {
        [TestMethod]
        public void OAMDATA_OnlyWritesMoveToTheNextAddress()
        {
            var screen = new TestScreen();

            screen.Write(OAMADDR, 0x10);
            screen.Write(OAMDATA, 0x11);
            screen.Write(OAMDATA, 0x22);

            screen.Write(OAMADDR, 0x10);
            Assert.AreEqual(0x11, screen.Read(OAMDATA));
            Assert.AreEqual(0x11, screen.Read(OAMDATA));
            screen.Write(OAMADDR, 0x11);
            Assert.AreEqual(0x22, screen.Read(OAMDATA));
        }

        [TestMethod]
        public void OAMDATA_WritePastTheEnd_ContinuesAtTheStart()
        {
            var screen = new TestScreen();

            screen.Write(OAMADDR, 0xFF);
            screen.Write(OAMDATA, 0x11);
            screen.Write(OAMDATA, 0x22);

            screen.Write(OAMADDR, 0x00);
            Assert.AreEqual(0x22, screen.Read(OAMDATA));
        }

        /// <summary>
        ///     Bits 2-4 of the attributes don't exist in memory
        /// </summary>
        [TestMethod]
        [DataRow(0, 0xFF)]
        [DataRow(1, 0xFF)]
        [DataRow(2, 0xE3, DisplayName = "Attributes")]
        [DataRow(3, 0xFF)]
        [DataRow(0xFE, 0xE3, DisplayName = "Attributes of the last sprite")]
        public void OAMDATA_Read_ReturnsTheBitsThatExist(int address, int expected)
        {
            var screen = new TestScreen();

            screen.Write(OAMADDR, (byte)address);
            screen.Write(OAMDATA, 0xFF);
            screen.Write(OAMADDR, (byte)address);

            Assert.AreEqual((byte)expected, screen.Read(OAMDATA));
        }

        /// <summary>
        ///     The PPU does this while it loads the sprites of each scanline, so games don't have to set OAMADDR before every
        ///     transfer
        /// </summary>
        [TestMethod]
        [DataRow((int)Everything, 0x11, DisplayName = "Rendering enabled")]
        [DataRow(0, 0x22, DisplayName = "Rendering disabled")]
        public void OAMADDR_IsSetTo0WhileRendering(int mask, int expected)
        {
            var screen = new TestScreen();
            screen.SetSprite(0, x: 0, y: 0x11, tile: 0);
            screen.SetSprite(1, x: 0, y: 0x22, tile: 0);

            screen.Write(PPUMASK, (byte)mask);
            screen.Write(OAMADDR, 4);
            screen.RunFrame();

            Assert.AreEqual((byte)expected, screen.Read(OAMDATA));
        }
    }
}
