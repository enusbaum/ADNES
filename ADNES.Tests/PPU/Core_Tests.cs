using ADNES.Cartridge.Mappers;
using ADNES.PPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for PPU timing and rendering
    ///     https://wiki.nesdev.com/w/index.php/PPU_rendering
    /// </summary>
    [TestClass]
    public class Core_Tests
    {
        private const int PPUMASK = 0x2001;
        private const byte ShowBackground = 0x08;

        /// <summary>
        ///     Ticks the PPU until the next frame is ready and returns the number of cycles it took
        /// </summary>
        private static long RunFrame(Core ppu)
        {
            var start = ppu.Cycles;
            do
            {
                ppu.Tick();
            } while (!ppu.FrameReady);

            ppu.FrameReady = false;
            return ppu.Cycles - start;
        }

        [TestMethod]
        public void Frame_RenderingDisabled_Is262ScanlinesOf341Cycles()
        {
            var ppu = new Core(new NROM(new byte[1], null), (oam, _, _) => oam);
            RunFrame(ppu);

            Assert.AreEqual(89342, RunFrame(ppu));
            Assert.AreEqual(89342, RunFrame(ppu));
        }

        [TestMethod]
        public void Frame_RenderingEnabled_SkipsOneCycleEveryOtherFrame()
        {
            var mapper = new NROM(new byte[1], null);
            var ppu = new Core(mapper, (oam, _, _) => oam);
            mapper.WriteByte(PPUMASK, ShowBackground);
            RunFrame(ppu);

            var first = RunFrame(ppu);
            var second = RunFrame(ppu);

            Assert.AreEqual(1, System.Math.Abs(first - second));
            Assert.AreEqual(89342 + 89341, first + second);
            Assert.AreEqual(first, RunFrame(ppu));
        }
    }
}
