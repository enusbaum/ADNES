using ADNES.Cartridge.Mappers.Enums;
using ADNES.Common.Extensions;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 4 (MMC3)
    ///
    ///     PRG ROM: two times 8KB switchable, and the last 16KB, up to 512KB
    ///     CHR ROM: two times 2KB and four times 1KB switchable, up to 256KB
    ///
    ///     It can also interrupt the CPU at a certain scanline. Games use that to change the scroll position halfway down the
    ///     screen, for example to keep a status bar in place.
    ///
    ///     More Info: https://www.nesdev.org/wiki/MMC3
    /// </summary>
    internal class MMC3 : MapperBase
    {
        /// <summary>
        ///     The selected banks: 0 and 1 are the 2KB CHR banks, 2-5 the 1KB CHR banks, 6 and 7 the PRG banks
        /// </summary>
        private readonly int[] _banks = [0, 2, 4, 5, 6, 7, 0, 1];

        /// <summary>
        ///     Bits 0-2 are the bank that gets selected next, bit 6 is the PRG mode and bit 7 the CHR mode
        /// </summary>
        private byte _bankSelect;

        private readonly ScanlineCounter _scanlineCounter = new();

        public override bool IRQ => _scanlineCounter.IRQ;

        public MMC3(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring) : base(prgRom, chrRom, mirroring)
        {
            SwitchBanks();
        }

        public override void WatchPPUAddress(int address, bool isRead, long cycle) =>
            _scanlineCounter.WatchPPUAddress(address, cycle);

        /// <summary>
        ///     There are four pairs of registers. The lowest bit of the address selects one of the two.
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data)
        {
            switch (offset & 0xE001)
            {
                case 0x8000:
                    _bankSelect = data;
                    SwitchBanks();
                    break;
                case 0x8001:
                    _banks[_bankSelect & 0x07] = data;
                    SwitchBanks();
                    break;
                case 0xA000:
                    if (NametableMirroring != NametableMirroring.FourScreen)
                        NametableMirroring = data.IsBitSet(0) ? NametableMirroring.Horizontal : NametableMirroring.Vertical;
                    break;
                case 0xA001:
                    //Bit 7 enables PRG RAM. The MMC6 has the same mapper number, but it's one of two bits there: 5 for the lower
                    //and 7 for the upper half. Bit 6 is write protection, which we leave out because the MMC6 doesn't have it.
                    //https://www.nesdev.org/wiki/MMC3#iNES_Mapper_004_and_MMC6
                    IsPrgRamEnabled = (data & 0xA0) != 0;
                    break;
                case 0xC000:
                    _scanlineCounter.Latch = data;
                    break;
                case 0xC001:
                    _scanlineCounter.Reload();
                    break;
                case 0xE000:
                    _scanlineCounter.DisableIRQ();
                    break;
                case 0xE001:
                    _scanlineCounter.EnableIRQ();
                    break;
            }
        }

        /// <summary>
        ///     Connects the banks that were selected
        /// </summary>
        private void SwitchBanks()
        {
            //The CHR mode decides which half has the larger banks. Their numbers are in 1KB units with the low bit ignored.
            var (large, small) = _bankSelect.IsBitSet(7) ? (0x1000, 0x0000) : (0x0000, 0x1000);
            SwitchCHR(large, 2 * KB, _banks[0] >> 1);
            SwitchCHR(large + 0x800, 2 * KB, _banks[1] >> 1);
            for (var i = 0; i < 4; i++)
                SwitchCHR(small + i * 0x400, 1 * KB, _banks[2 + i]);

            //The PRG mode swaps the first bank with the second to last one, which is always connected
            var (switchable, secondToLast) = _bankSelect.IsBitSet(6) ? (0xC000, 0x8000) : (0x8000, 0xC000);
            SwitchPRG(switchable, 8 * KB, _banks[6]);
            SwitchPRG(0xA000, 8 * KB, _banks[7]);
            SwitchPRG(secondToLast, 8 * KB, -2);
            SwitchPRG(0xE000, 8 * KB, -1);
        }

        /// <summary>
        ///     Counts scanlines, and signals an IRQ once it reaches 0
        ///
        ///     The PPU reads the background from one pattern table and then the sprites from the other. That makes bit 12 of the
        ///     address change from 0 to 1 once per scanline, which is what's really being counted.
        ///
        ///     https://www.nesdev.org/wiki/MMC3#IRQ_Specifics
        /// </summary>
        private class ScanlineCounter
        {
            /// <summary>
            ///     Bit 12 is 0 for the nametables as well, which the PPU reads before every pattern. The MMC3 filters those out by
            ///     ignoring anything that doesn't last for more than 3 CPU cycles.
            /// </summary>
            private const int FilteredCycles = 3 * 3;

            private int _counter;
            private bool _isIRQEnabled;
            private bool _isUpperTable;
            private long _lowerTableSince;

            /// <summary>
            ///     Value that the counter starts over with on the scanline after it has reached 0
            /// </summary>
            public byte Latch { get; set; }

            public bool IRQ { get; private set; }

            /// <summary>
            ///     Makes the counter start over on the next scanline
            /// </summary>
            public void Reload() => _counter = 0;

            public void EnableIRQ() => _isIRQEnabled = true;

            /// <summary>
            ///     This is also how games acknowledge the IRQ. The counter isn't affected.
            /// </summary>
            public void DisableIRQ()
            {
                _isIRQEnabled = false;
                IRQ = false;
            }

            public void WatchPPUAddress(int address, long cycle)
            {
                var wasUpperTable = _isUpperTable;
                _isUpperTable = (address & 0x1000) != 0;

                if (wasUpperTable && !_isUpperTable)
                    _lowerTableSince = cycle;
                else if (!wasUpperTable && _isUpperTable && cycle - _lowerTableSince > FilteredCycles)
                    CountScanline();
            }

            /// <summary>
            ///     With a latch of 0 this signals an IRQ on every scanline. Some revisions of the chip only do so once.
            /// </summary>
            private void CountScanline()
            {
                if (_counter == 0)
                    _counter = Latch;
                else
                    _counter--;

                if (_counter == 0 && _isIRQEnabled)
                    IRQ = true;
            }
        }
    }
}
