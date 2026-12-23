using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Tests.PPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Cartridge.Mappers
{
    /// <summary>
    ///     Unit Tests for Mapper 4 (MMC3)
    ///     https://www.nesdev.org/wiki/MMC3
    /// </summary>
    [TestClass]
    public class MMC3_Tests
    {
        //Registers
        private const int BankSelect = 0x8000;
        private const int BankData = 0x8001;
        private const int Mirroring = 0xA000;
        private const int PRGRAMProtect = 0xA001;
        private const int IRQLatch = 0xC000;
        private const int IRQReload = 0xC001;
        private const int IRQDisable = 0xE000;
        private const int IRQEnable = 0xE001;

        /// <summary>
        ///     PPU cycle that the counter is clocked in
        /// </summary>
        private long _cycle;

        /// <summary>
        ///     Creates an MMC3 mapper where every byte is the number of its bank: 8KB each in PRG ROM and 1KB in CHR ROM
        /// </summary>
        private static MMC3 CreateMapper(int prgBanks = 16, int chrBanks = 128,
            NametableMirroring mirroring = NametableMirroring.Vertical) =>
            new(TestRom.BuildBanks(prgBanks, size: 8), TestRom.BuildBanks(chrBanks, size: 1), mirroring);

        private static void SelectBank(MMC3 mapper, int register, int bank, int mode = 0)
        {
            mapper.WriteByte(BankSelect, (byte)(mode | register));
            mapper.WriteByte(BankData, (byte)bank);
        }

        private static void AssertPRGBanks(MMC3 mapper, params int[] expected)
        {
            for (var i = 0; i < 4; i++)
            {
                Assert.AreEqual((byte)expected[i], mapper.ReadByte(0x8000 + i * 0x2000), $"${0x8000 + i * 0x2000:X4}");
                Assert.AreEqual((byte)expected[i], mapper.ReadByte(0x9FFF + i * 0x2000), $"${0x9FFF + i * 0x2000:X4}");
            }
        }

        private static void AssertCHRBanks(MMC3 mapper, params int[] expected)
        {
            for (var i = 0; i < 8; i++)
            {
                Assert.AreEqual((byte)expected[i], mapper.ReadByte(i * 0x400), $"${i * 0x400:X4}");
                Assert.AreEqual((byte)expected[i], mapper.ReadByte(i * 0x400 + 0x3FF), $"${i * 0x400 + 0x3FF:X4}");
            }
        }

        /// <summary>
        ///     Bit 6 of the bank select register swaps the windows at $8000 and $C000. It has an effect right away, without
        ///     having to select the banks again.
        /// </summary>
        [TestMethod]
        [DataRow(0x00, new[] { 3, 5, 14, 15 })]
        [DataRow(0x40, new[] { 14, 5, 3, 15 })]
        public void PRGBanks_TwoAreSwitchable_LastOnesAreFixed(int mode, int[] expected)
        {
            var mapper = CreateMapper();

            SelectBank(mapper, 6, 3);
            SelectBank(mapper, 7, 5);
            mapper.WriteByte(BankSelect, (byte)mode);

            AssertPRGBanks(mapper, expected);
        }

        [TestMethod]
        public void PowerOn_LastBankIsFixed()
        {
            var mapper = CreateMapper();

            Assert.AreEqual(14, mapper.ReadByte(0xC000));
            Assert.AreEqual(15, mapper.ReadByte(0xFFFF));
        }

        /// <summary>
        ///     Bit 7 of the bank select register swaps the lower and upper half
        /// </summary>
        [TestMethod]
        [DataRow(0x00, new[] { 20, 21, 30, 31, 42, 43, 44, 45 })]
        [DataRow(0x80, new[] { 42, 43, 44, 45, 20, 21, 30, 31 })]
        public void CHRBanks_TwoOf2KBAndFourOf1KB(int mode, int[] expected)
        {
            var mapper = CreateMapper();

            //The lowest bit of 2KB banks is ignored
            SelectBank(mapper, 0, 20);
            SelectBank(mapper, 1, 31);
            for (var register = 2; register <= 5; register++)
                SelectBank(mapper, register, 40 + register);
            mapper.WriteByte(BankSelect, (byte)mode);

            AssertCHRBanks(mapper, expected);
        }

        [TestMethod]
        public void Banks_BeyondROMSize_Wrap()
        {
            var mapper = CreateMapper(prgBanks: 4, chrBanks: 8);

            SelectBank(mapper, 6, 5);
            SelectBank(mapper, 2, 11);

            Assert.AreEqual(1, mapper.ReadByte(0x8000));
            Assert.AreEqual(3, mapper.ReadByte(0x1000));
        }

        /// <summary>
        ///     Only the lowest address line and the upper three are connected, so every register is visible at many addresses
        /// </summary>
        [TestMethod]
        public void Registers_AreMirrored()
        {
            var mapper = CreateMapper();

            mapper.WriteByte(0x9FFE, 6);
            mapper.WriteByte(0x9FFF, 9);
            mapper.WriteByte(0xBFFE, 1);

            Assert.AreEqual(9, mapper.ReadByte(0x8000));
            Assert.AreEqual(NametableMirroring.Horizontal, mapper.NametableMirroring);
        }

        [TestMethod]
        public void Mirroring_IsSwitchable()
        {
            var mapper = CreateMapper();

            mapper.WriteByte(Mirroring, 1);
            Assert.AreEqual(NametableMirroring.Horizontal, mapper.NametableMirroring);

            mapper.WriteByte(Mirroring, 0);
            Assert.AreEqual(NametableMirroring.Vertical, mapper.NametableMirroring);
        }

        /// <summary>
        ///     Cartridges with their own VRAM, such as Rad Racer II, aren't affected by it
        /// </summary>
        [TestMethod]
        public void Mirroring_WithFourScreens_HasNoEffect()
        {
            var mapper = CreateMapper(mirroring: NametableMirroring.FourScreen);

            mapper.WriteByte(Mirroring, 1);

            Assert.AreEqual(NametableMirroring.FourScreen, mapper.NametableMirroring);
        }

        /// <summary>
        ///     Low G Man only works if its PRG RAM can be disconnected. StarTropics has an MMC6, where some of the bits have
        ///     another meaning, but at least one of these two is always set while it uses PRG RAM.
        /// </summary>
        [TestMethod]
        [DataRow(0x00, false)]
        [DataRow(0x40, false)]
        [DataRow(0x80, true)]
        [DataRow(0xC0, true, DisplayName = "Write protection, which is something else on the MMC6")]
        [DataRow(0xF0, true, DisplayName = "MMC6, both halves enabled")]
        [DataRow(0x30, true, DisplayName = "MMC6, only the lower half enabled")]
        public void PRGRAM_CanBeDisabled(int value, bool isEnabled)
        {
            var mapper = CreateMapper();
            mapper.WriteByte(0x7000, 0x12);

            mapper.WriteByte(PRGRAMProtect, (byte)value);
            Assert.AreEqual(isEnabled ? 0x12 : 0x70, mapper.ReadByte(0x7000));

            mapper.WriteByte(PRGRAMProtect, 0x80);
            Assert.AreEqual(0x12, mapper.ReadByte(0x7000));
        }

        /// <summary>
        ///     Moves the PPU to the upper pattern table after it was at the lower one, which the MMC3 counts as a scanline
        /// </summary>
        private void ClockCounter(MMC3 mapper, int times = 1, int cyclesAtLowerTable = 10)
        {
            for (var i = 0; i < times; i++)
            {
                _cycle += 100;
                mapper.WatchPPUAddress(0x0FFF, true, _cycle);
                _cycle += cyclesAtLowerTable;
                mapper.WatchPPUAddress(0x1000, true, _cycle);
            }
        }

        private static void StartCounter(MMC3 mapper, byte scanlines)
        {
            mapper.WriteByte(IRQLatch, scanlines);
            mapper.WriteByte(IRQReload, 0);
            mapper.WriteByte(IRQEnable, 0);
        }

        /// <summary>
        ///     The first scanline loads the counter, and the IRQ is signaled once it has counted down to 0. After that it
        ///     starts over by itself.
        /// </summary>
        [TestMethod]
        [DataRow(1)]
        [DataRow(3)]
        [DataRow(255)]
        public void IRQ_IsSignaledAfterScanlines(int scanlines)
        {
            var mapper = CreateMapper();
            StartCounter(mapper, (byte)scanlines);

            for (var i = 0; i < 2; i++)
            {
                ClockCounter(mapper, scanlines);
                Assert.IsFalse(mapper.IRQ, $"Before, time {i}");

                ClockCounter(mapper);
                Assert.IsTrue(mapper.IRQ, $"After, time {i}");

                mapper.WriteByte(IRQDisable, 0);
                Assert.IsFalse(mapper.IRQ, $"Acknowledged, time {i}");
                mapper.WriteByte(IRQEnable, 0);
            }
        }

        [TestMethod]
        public void IRQ_LatchOf0_IsSignaledOnEveryScanline()
        {
            var mapper = CreateMapper();
            StartCounter(mapper, 0);

            for (var i = 0; i < 3; i++)
            {
                ClockCounter(mapper);
                Assert.IsTrue(mapper.IRQ);
                mapper.WriteByte(IRQDisable, 0);
                mapper.WriteByte(IRQEnable, 0);
            }
        }

        /// <summary>
        ///     The counter can't be stopped, only what happens when it reaches 0
        /// </summary>
        [TestMethod]
        public void IRQ_WhileDisabled_CounterStillRuns()
        {
            var mapper = CreateMapper();
            StartCounter(mapper, 3);
            mapper.WriteByte(IRQDisable, 0);

            ClockCounter(mapper, 4);
            Assert.IsFalse(mapper.IRQ, "Disabled");
            mapper.WriteByte(IRQEnable, 0);
            Assert.IsFalse(mapper.IRQ, "Enabled too late");
            ClockCounter(mapper, 3);
            Assert.IsFalse(mapper.IRQ, "Not there yet");
            ClockCounter(mapper);
            Assert.IsTrue(mapper.IRQ, "Second time");
        }

        [TestMethod]
        public void IRQ_NewLatchValue_IsUsedAfterTheCounterRunsOut()
        {
            var mapper = CreateMapper();
            StartCounter(mapper, 3);
            ClockCounter(mapper);

            mapper.WriteByte(IRQLatch, 1);
            ClockCounter(mapper, 2);
            Assert.IsFalse(mapper.IRQ, "Still the old value");
            ClockCounter(mapper);
            Assert.IsTrue(mapper.IRQ, "Old value");

            mapper.WriteByte(IRQDisable, 0);
            mapper.WriteByte(IRQEnable, 0);
            ClockCounter(mapper, 2);
            Assert.IsTrue(mapper.IRQ, "New value");
        }

        [TestMethod]
        public void IRQ_Reload_StartsOver()
        {
            var mapper = CreateMapper();
            StartCounter(mapper, 3);
            ClockCounter(mapper, 3);

            mapper.WriteByte(IRQReload, 0);
            ClockCounter(mapper, 3);
            Assert.IsFalse(mapper.IRQ);
            ClockCounter(mapper);
            Assert.IsTrue(mapper.IRQ);
        }

        /// <summary>
        ///     Between two patterns the PPU is at a nametable for a moment, which counts as the lower table. The MMC3 ignores it
        ///     unless it lasts for more than 3 CPU cycles, which are 9 of the PPU.
        /// </summary>
        [TestMethod]
        [DataRow(4, false)]
        [DataRow(9, false)]
        [DataRow(10, true)]
        public void IRQ_BriefChanges_AreNotCounted(int cycles, bool isCounted)
        {
            var mapper = CreateMapper();
            StartCounter(mapper, 0);
            mapper.WatchPPUAddress(0x1000, true, 0);
            mapper.WriteByte(IRQDisable, 0);
            mapper.WriteByte(IRQEnable, 0);

            ClockCounter(mapper, times: 1, cycles);

            Assert.AreEqual(isCounted, mapper.IRQ);
        }

        [TestMethod]
        public void IRQ_StayingAtTheUpperTable_IsNotCounted()
        {
            var mapper = CreateMapper();
            StartCounter(mapper, 1);
            ClockCounter(mapper);

            for (var i = 0; i < 5; i++)
                mapper.WatchPPUAddress(0x1000, true, _cycle += 100);

            Assert.IsFalse(mapper.IRQ);
        }

        /// <summary>
        ///     Draws a frame with a real PPU. The counter is loaded on the pre-render scanline, so with a value of 10 the IRQ is
        ///     signaled at the end of the 10th visible one.
        ///
        ///     If the tables are the other way around, it's when the PPU starts to read the tiles of the next scanline. The
        ///     pre-render scanline counts twice then: once for its own tiles and once for those of the first visible one.
        /// </summary>
        [TestMethod]
        [DataRow(TestScreen.SpritesFromTable1, 9, 261)]
        [DataRow(TestScreen.BackgroundFromTable1, 8, 325)]
        public void IRQ_WithPPU_IsSignaledAtTheRightPosition(byte control, int expectedScanline, int expectedCycle)
        {
            var mapper = CreateMapper();
            var screen = new TestScreen(mapper);
            screen.Render(control: control);
            StartCounter(mapper, 10);

            //Go to the end of the frame, from where the pre-render scanline is part of the next one
            for (var i = 0; i < 241 * 341; i++)
                screen.PPU.Tick();
            Assert.IsTrue(mapper.IRQ, "In this frame");
            mapper.WriteByte(IRQReload, 0);
            mapper.WriteByte(IRQDisable, 0);
            mapper.WriteByte(IRQEnable, 0);
            screen.RunFrame();

            var cycles = 0;
            for (; !mapper.IRQ; cycles++)
                screen.PPU.Tick();

            Assert.AreEqual((expectedScanline, expectedCycle), (cycles / 341, cycles % 341));
        }
    }
}
