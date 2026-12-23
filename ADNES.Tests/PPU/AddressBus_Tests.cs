using System.Collections.Generic;
using System.Linq;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for which address is on the PPU's bus, as cartridges can see it even when it's not for them
    ///
    ///     https://www.nesdev.org/wiki/PPU_pinout
    /// </summary>
    [TestClass]
    public class AddressBus_Tests
    {
        private class RecordingCartridge() : MapperBase(new byte[0x8000], null, NametableMirroring.Vertical)
        {
            public List<(long Cycle, int Address, bool IsRead)> Log { get; } = [];

            public override void WatchPPUAddress(int address, bool isRead, long cycle) => Log.Add((cycle, address, isRead));
        }

        private readonly RecordingCartridge _cartridge = new();
        private readonly TestScreen _screen;

        public AddressBus_Tests() => _screen = new TestScreen(_cartridge);

        private int[] Addresses => _cartridge.Log.Select(entry => entry.Address).ToArray();

        /// <summary>
        ///     Every read takes 2 cycles, and there's one at all times. The tiles of the background take 4 reads each: nametable,
        ///     attributes and two for the pattern. Sprites take as many, although those of the nametable have no purpose.
        /// </summary>
        [TestMethod]
        public void Scanline_ReadsEveryOtherCycle()
        {
            _screen.Render(control: TestScreen.SpritesFromTable1);
            _cartridge.Log.Clear();
            var start = _screen.PPU.Cycles;

            for (var i = 0; i < 341; i++)
                _screen.PPU.Tick();

            var log = _cartridge.Log.Select(entry => (Cycle: (int)(entry.Cycle - start), entry.Address)).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(0, 170).Select(i => i * 2 + 1).ToArray(), log.Select(entry => entry.Cycle).ToArray());

            string Describe(int address) => address switch
            {
                < 0x1000 => "background",
                < 0x2000 => "sprite",
                _ => (address & 0x3FF) < 0x3C0 ? "nametable" : "attributes"
            };
            string[] At(int cycle) => log.SkipWhile(entry => entry.Cycle < cycle).Take(4).Select(entry => Describe(entry.Address)).ToArray();
            string[] tile = ["nametable", "attributes", "background", "background"];
            CollectionAssert.AreEqual(tile, At(1), "First tile");
            CollectionAssert.AreEqual(tile, At(249), "Last tile");
            CollectionAssert.AreEqual(new[] { "nametable", "nametable", "sprite", "sprite" }, At(257), "First sprite");
            CollectionAssert.AreEqual(new[] { "nametable", "nametable", "sprite", "sprite" }, At(313), "Last sprite");
            CollectionAssert.AreEqual(tile, At(321), "First tile of the next scanline");

            //The last two are at the nametable of the tile that the next scanline starts with
            CollectionAssert.AreEqual(new[] { 0x2002, 0x2002 }, Addresses[^2..]);

            Assert.IsTrue(_cartridge.Log.All(entry => entry.IsRead));
        }

        [TestMethod]
        public void PPUADDR_WhileNotRendering_IsOnTheBus()
        {
            _cartridge.Log.Clear();

            _screen.SetVRAMAddress(0x1234);
            CollectionAssert.AreEqual(new[] { 0x1234 }, Addresses, "Only once both halves were written");

            _screen.Write(TestScreen.PPUDATA, 0);
            _screen.Read(TestScreen.PPUDATA);
            CollectionAssert.AreEqual(new[] { 0x1234, 0x1235, 0x1236 }, Addresses, "Moves on after each access");
            Assert.IsFalse(_cartridge.Log.Any(entry => entry.IsRead));
        }

        /// <summary>
        ///     The PPU needs the bus for the tiles. Mega Man 3 and Crystalis write to PPUADDR at that time, and the MMC3 would
        ///     count it as another scanline if it saw that.
        /// </summary>
        [TestMethod]
        [DataRow(0, DisplayName = "First scanline")]
        [DataRow(239, DisplayName = "Last scanline")]
        [DataRow(261, DisplayName = "Pre-render scanline")]
        public void PPUADDR_WhileRendering_IsNotOnTheBus(int scanline)
        {
            _screen.Render();
            for (var i = 0; i < scanline * 341; i++)
                _screen.PPU.Tick();
            _cartridge.Log.Clear();

            _screen.SetVRAMAddress(0x1234);
            _screen.Write(TestScreen.PPUDATA, 0);

            Assert.AreEqual(0, _cartridge.Log.Count);
        }

        [TestMethod]
        public void PPUADDR_WhenRenderingEnds_ReturnsToTheBus()
        {
            _screen.Render();
            for (var i = 0; i < 240 * 341 - 1; i++)
                _screen.PPU.Tick();
            _cartridge.Log.Clear();

            for (var i = 0; i < 341; i++)
                _screen.PPU.Tick();

            //It's used for scrolling, so by now it's at the row of tiles below the picture: the first one of nametable 2
            CollectionAssert.AreEqual(new[] { 0x0802 }, Addresses);
        }

        [TestMethod]
        public void PPUADDR_WhenRenderingIsDisabled_ReturnsToTheBus()
        {
            _screen.Render();
            for (var i = 0; i < 100; i++)
                _screen.PPU.Tick();
            _cartridge.Log.Clear();

            _screen.Write(TestScreen.PPUMASK, 0);

            Assert.AreEqual(1, _cartridge.Log.Count);
        }
    }
}
