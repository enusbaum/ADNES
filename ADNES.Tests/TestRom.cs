using System;
using System.Collections.Generic;

namespace ADNES.Tests
{
    /// <summary>
    ///     Builds iNES ROM images for use in tests
    ///     https://wiki.nesdev.com/w/index.php/INES
    /// </summary>
    internal static class TestRom
    {
        /// <summary>
        ///     Numbers of all the supported mappers, for tests of what they have in common
        /// </summary>
        public static IEnumerable<object[]> Mappers => [[0], [1], [2], [3]];

        /// <summary>
        ///     Builds an iNES ROM image with the specified mapper and bank counts
        /// </summary>
        public static byte[] Build(int mapper, byte prgBanks, byte chrBanks)
        {
            var rom = new byte[16 + prgBanks * 0x4000 + chrBanks * 0x2000];
            rom[0] = (byte)'N';
            rom[1] = (byte)'E';
            rom[2] = (byte)'S';
            rom[3] = 0x1A;
            rom[4] = prgBanks;
            rom[5] = chrBanks;
            rom[6] = (byte)((mapper & 0x0F) << 4);
            rom[7] = (byte)(mapper & 0xF0);
            return rom;
        }

        /// <summary>
        ///     Builds an NROM image that runs the given program from $C000
        ///
        ///     The NMI handler is at $D000 and consists of only an RTI
        /// </summary>
        public static byte[] BuildProgram(params byte[] program)
        {
            var rom = Build(mapper: 0, prgBanks: 1, chrBanks: 1);
            Array.Copy(program, 0, rom, 16, program.Length);
            rom[16 + 0x1000] = 0x40; //RTI
            rom[16 + 0x3FFB] = 0xD0; //NMI Vector ($D000)
            rom[16 + 0x3FFD] = 0xC0; //Reset Vector ($C000)
            return rom;
        }
    }
}
