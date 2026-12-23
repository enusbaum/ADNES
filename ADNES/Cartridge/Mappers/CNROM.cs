using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 3 (CNROM)
    ///
    ///     PRG ROM: up to 32KB, not switchable
    ///     CHR ROM: 8KB switchable. Up to 32KB, although some cartridges made after the NES was discontinued have up to 2MB.
    ///
    ///     More Info: https://wiki.nesdev.com/w/index.php/CNROM
    /// </summary>
    internal class CNROM(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring) : MapperBase(prgRom, chrRom, mirroring)
    {
        /// <summary>
        ///     The only register is the number of the CHR bank
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data) => SwitchCHR(0x0000, 8 * KB, data);
    }
}
