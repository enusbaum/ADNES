using System;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Tests
{
    /// <summary>
    ///     A cartridge with RAM at $8000-$FFFF instead of ROM, for CPU tests that write to those addresses
    ///
    ///     As with NROM, a program of up to 16KB is mirrored at $8000 and $C000
    /// </summary>
    internal class RAMCartridge : MapperBase
    {
        private readonly byte[] _ram = new byte[0x8000];

        public RAMCartridge(byte[] program) : base(new byte[0x8000], null, NametableMirroring.Horizontal)
        {
            Array.Copy(program, 0, _ram, 0, program.Length);
            Array.Copy(program, 0, _ram, 0x4000, program.Length);
        }

        public override byte ReadByte(int offset) => offset >= 0x8000 ? _ram[offset - 0x8000] : (byte)0x0;

        public override void WriteByte(int offset, byte data)
        {
            if (offset >= 0x8000)
                _ram[offset - 0x8000] = data;
        }
    }
}
