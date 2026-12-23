using System;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Common.Extensions;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 1 (MMC1)
    ///
    ///     PRG ROM: 32KB switchable, or 16KB switchable and 16KB fixed, up to 512KB
    ///     CHR ROM: 8KB switchable, or two times 4KB, up to 128KB
    ///
    ///     More Info: https://wiki.nesdev.com/w/index.php/MMC1
    /// </summary>
    internal class MMC1 : MapperBase
    {
        /// <summary>
        ///     Number of 16KB PRG ROM Banks on this Cartridge
        /// </summary>
        private readonly int _prgRomBanks;

        //Load Register, which collects the bits of a value until there are five
        private int _registerShift;
        private int _registerShiftOffset;

        //Internal Registers, the Control Register powers on with the last PRG bank fixed at $C000
        private int _registerControl = 0x0C;
        private int _chrBank0;
        private int _chrBank1;
        private int _prgBank;

        public MMC1(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring = NametableMirroring.Horizontal)
            : base(prgRom, chrRom, mirroring)
        {
            _prgRomBanks = prgRom.Length / (16 * KB);
            SwitchBanks();
        }

        /// <summary>
        ///     The Load Register is too slow for two writes in a row, so it ignores the second one unless it's a reset
        ///
        ///     https://www.nesdev.org/wiki/MMC1#Consecutive-cycle_writes
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        public override void WriteConsecutiveByte(int offset, byte data)
        {
            if (offset >= 0x8000 && !data.IsBitSet(7))
                return;

            WriteByte(offset, data);
        }

        /// <summary>
        ///     Load Register is mapped to $8000->$FFFF in the Mapper Memory Space
        ///
        ///     From there, the Load Register processes the write one bit at a time shifting left, until 5 writes
        ///     at which point we write to the internal register mapped to the given address of the final write.
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data)
        {
            if (data.IsBitSet(7))
            {
                //Write Control with (Control OR $0C),
                //locking PRG ROM at $C000-$FFFF to the last bank.
                _registerControl |= 0x0C;
                SwitchBanks();

                //Reset Shift Register
                _registerShiftOffset = 0;
                _registerShift = 0;
                return;
            }

            _registerShift |= (data & 1) << _registerShiftOffset;
            _registerShiftOffset++;

            //5th write gets written to the internal registers
            if (_registerShiftOffset == 5)
            {
                WriteInternalRegister(offset, _registerShift);
                _registerShiftOffset = 0;
                _registerShift = 0;
            }
        }

        /// <summary>
        ///     Determines, based on the offset of the write, which internal register
        ///     will be written to:
        ///
        ///     Internal Registers:
        ///     $8000->$9FFF == Control Register
        ///     $A000->$BFFF == CHR0 Register
        ///     $C000->$DFFF == CHR1 Register
        ///     $E000->$FFFF == PRG Register
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="value"></param>
        private void WriteInternalRegister(int offset, int value)
        {
            switch (offset)
            {
                case <= 0x9FFF:
                    _registerControl = value;
                    NametableMirroring = (value & 0x03) switch
                    {
                        0 => NametableMirroring.SingleLower,
                        1 => NametableMirroring.SingleUpper,
                        2 => NametableMirroring.Vertical,
                        _ => NametableMirroring.Horizontal
                    };
                    break;
                case <= 0xBFFF:
                    _chrBank0 = value;
                    break;
                case <= 0xDFFF:
                    _chrBank1 = value;
                    break;
                default:
                    _prgBank = value & 0x0F;
                    IsPrgRamEnabled = (value & 0x10) == 0;
                    break;
            }

            SwitchBanks();
        }

        /// <summary>
        ///     Connects the banks that the internal registers have selected
        /// </summary>
        private void SwitchBanks()
        {
            //Bit 4 of the Control Register is the CHR mode
            if ((_registerControl & 0x10) == 0)
            {
                //8KB, but the bank number is in 4KB units with the low bit ignored
                SwitchCHR(0x0000, 8 * KB, _chrBank0 >> 1);
            }
            else
            {
                SwitchCHR(0x0000, 4 * KB, _chrBank0);
                SwitchCHR(0x1000, 4 * KB, _chrBank1);
            }

            //The PRG bank number only reaches 16 banks (256KB). Cartridges with 512KB use bit 4 of the CHR bank to select which
            //half of PRG ROM that's in: https://www.nesdev.org/wiki/SxROM#SUROM
            var firstPrgBank = _prgRomBanks > 16 ? _chrBank0 & 0x10 : 0;
            var lastPrgBank = Math.Min(firstPrgBank + 16, _prgRomBanks) - 1;
            var prgBank = firstPrgBank + _prgBank;

            //Bits 2-3 are the PRG mode
            switch (_registerControl >> 2 & 0x03)
            {
                case 0:
                case 1: //32KB Switched, but the bank number is in 16KB units with the low bit ignored
                    SwitchPRG(0x8000, 32 * KB, prgBank >> 1);
                    break;
                case 2: //16KB Fixed (First) + 16KB Switched
                    SwitchPRG(0x8000, 16 * KB, firstPrgBank);
                    SwitchPRG(0xC000, 16 * KB, prgBank);
                    break;
                case 3: //16KB Switched + 16KB Fixed (Last)
                    SwitchPRG(0x8000, 16 * KB, prgBank);
                    SwitchPRG(0xC000, 16 * KB, lastPrgBank);
                    break;
            }
        }
    }
}
