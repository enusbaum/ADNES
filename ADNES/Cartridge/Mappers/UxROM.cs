using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 2 (UxROM)
    ///
    ///     PRG ROM: 16KB switchable at $8000, and the last 16KB at $C000. Up to 256KB, although some cartridges made after the
    ///     NES was discontinued have up to 4MB.
    ///
    ///     More Info: https://wiki.nesdev.com/w/index.php/UxROM
    /// </summary>
    internal class UxROM : MapperBase
    {
        public UxROM(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring) : base(prgRom, chrRom, mirroring)
        {
            SwitchPRG(0xC000, 16 * KB, -1);
        }

        /// <summary>
        ///     The only register is the number of the PRG bank
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected override void WriteRegister(int offset, byte data) => SwitchPRG(0x8000, 16 * KB, data);
    }
}
