using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 66 (GxROM)
    ///
    ///     PRG ROM: 32KB switchable, up to 128KB
    ///     CHR ROM: 8KB switchable, up to 32KB
    ///
    ///     More Info: https://www.nesdev.org/wiki/GxROM
    /// </summary>
    internal class GxROM(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring) : MapperBase(prgRom, chrRom, mirroring)
    {
        /// <summary>
        ///     The only register holds the number of the PRG bank in the upper 4 bits, and that of the CHR bank in the lower 4
        ///
        ///     Nintendo's cartridges only use 2 bits of each, because they don't have more than 4 banks
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data)
        {
            SwitchPRG(0x8000, 32 * KB, data >> 4);
            SwitchCHR(0x0000, 8 * KB, data & 0x0F);
        }
    }
}
