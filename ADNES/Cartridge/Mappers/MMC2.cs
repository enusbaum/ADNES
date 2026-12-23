using ADNES.Cartridge.Mappers.Enums;
using ADNES.Common.Extensions;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 9 (MMC2), which only Mike Tyson's Punch-Out!! uses
    ///
    ///     PRG ROM: 8KB switchable, and the last 24KB, up to 128KB
    ///     CHR ROM: two times 4KB switchable, up to 128KB
    ///
    ///     Two CHR banks are selected for each half, and the tiles on screen decide which of them is connected: reading tile
    ///     $FD or $FE switches to the bank that was selected for it. That happens while the picture is being drawn, so it can
    ///     have more than 256 different tiles. The opponents are large enough to need that.
    ///
    ///     More Info: https://www.nesdev.org/wiki/MMC2
    /// </summary>
    internal class MMC2 : MapperBase
    {
        private readonly TileSwitchedWindow _lower = new();
        private readonly TileSwitchedWindow _upper = new();

        public MMC2(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring) : base(prgRom, chrRom, mirroring)
        {
            SwitchPRG(0xA000, 8 * KB, -3);
            SwitchPRG(0xC000, 16 * KB, -1);
        }

        /// <summary>
        ///     Each register is 4KB of addresses. There's none at $8000.
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data)
        {
            switch (offset & 0xF000)
            {
                case 0xA000:
                    SwitchPRG(0x8000, 8 * KB, data & 0x0F);
                    break;
                case 0xB000:
                    _lower.BankFD = data;
                    break;
                case 0xC000:
                    _lower.BankFE = data;
                    break;
                case 0xD000:
                    _upper.BankFD = data;
                    break;
                case 0xE000:
                    _upper.BankFE = data;
                    break;
                case 0xF000:
                    NametableMirroring = data.IsBitSet(0) ? NametableMirroring.Horizontal : NametableMirroring.Vertical;
                    break;
            }

            SwitchCHRBanks();
        }

        /// <summary>
        ///     Switches banks after the second half of tile $FD or $FE was read
        ///
        ///     The lower half is meant for sprites, and only reacts to the first row of the tile. That allows sprites to be closer
        ///     to each other than the 8 rows that a tile has.
        /// </summary>
        /// <param name="offset"></param>
        /// <returns></returns>
        protected override byte ReadCHR(int offset)
        {
            var data = base.ReadCHR(offset);

            switch (offset)
            {
                case 0x0FD8:
                    _lower.IsFE = false;
                    SwitchCHRBanks();
                    break;
                case 0x0FE8:
                    _lower.IsFE = true;
                    SwitchCHRBanks();
                    break;
                case >= 0x1FD8 and <= 0x1FDF:
                    _upper.IsFE = false;
                    SwitchCHRBanks();
                    break;
                case >= 0x1FE8 and <= 0x1FEF:
                    _upper.IsFE = true;
                    SwitchCHRBanks();
                    break;
            }

            return data;
        }

        private void SwitchCHRBanks()
        {
            SwitchCHR(0x0000, 4 * KB, _lower.Bank);
            SwitchCHR(0x1000, 4 * KB, _upper.Bank);
        }

        /// <summary>
        ///     One half of CHR
        /// </summary>
        private class TileSwitchedWindow
        {
            public int BankFD { get; set; }
            public int BankFE { get; set; }

            /// <summary>
            ///     Is $FE the last one of the two tiles that was read?
            /// </summary>
            public bool IsFE { get; set; }

            public int Bank => IsFE ? BankFE : BankFD;
        }
    }
}
