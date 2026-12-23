using ADNES.Cartridge.Mappers.Enums;
using ADNES.Common.Extensions;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 7 (AxROM)
    ///
    ///     PRG ROM: 32KB switchable, up to 256KB
    ///     Nametables: all four are the same one, which is switchable as well
    ///
    ///     More Info: https://www.nesdev.org/wiki/AxROM
    /// </summary>
    internal class AxROM(byte[] prgRom, byte[] chrRom) : MapperBase(prgRom, chrRom, NametableMirroring.SingleLower)
    {
        /// <summary>
        ///     The only register holds the number of the PRG bank in bits 0-2, and the nametable in bit 4
        ///
        ///     Bit 3 has no effect on Nintendo's cartridges, but is part of the bank number on some others that have 512KB
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data)
        {
            SwitchPRG(0x8000, 32 * KB, data & 0x0F);
            NametableMirroring = data.IsBitSet(4) ? NametableMirroring.SingleUpper : NametableMirroring.SingleLower;
        }
    }
}
