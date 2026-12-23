using System;
using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 0 (NROM), which is the absence of a mapper
    ///
    ///     PRG ROM is either 16KB, which is visible twice, or 32KB
    ///
    ///     Documentation: https://wiki.nesdev.com/w/index.php/NROM
    /// </summary>
    /// <param name="prgRom">PRG ROM, less than 16KB is allowed as well</param>
    /// <param name="chrRom">CHR ROM, or null to use CHR RAM</param>
    /// <param name="mirroring"></param>
    internal class NROM(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring = NametableMirroring.Horizontal)
        : MapperBase(Extend(prgRom, 16 * KB), Extend(chrRom, 8 * KB), mirroring)
    {
        /// <summary>
        ///     Adds zeros to the end of a ROM that's smaller than the given size
        /// </summary>
        private static byte[] Extend(byte[] rom, int size)
        {
            if (rom?.Length < size)
                Array.Resize(ref rom, size);

            return rom;
        }
    }
}
