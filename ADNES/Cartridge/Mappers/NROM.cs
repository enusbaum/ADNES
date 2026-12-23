using System;
using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 0 (NROM)
    ///     
    ///     Documentation: https://wiki.nesdev.com/w/index.php/NROM
    /// </summary>
    internal class NROM : MapperBase, IMapper
    {
        //ROM Internal Memory
        private readonly byte[] _prgRom = new byte[0x8000];
        private readonly byte[] _chrRom = new byte[0x2000];

        /// <summary>
        ///     Cartridges without CHR ROM have CHR RAM instead, which can be written to
        /// </summary>
        private readonly bool _useChrRam;

        public NametableMirroring NametableMirroring { get; set; }

        /// <summary>
        ///     Constructor
        /// </summary>
        /// <param name="prgRom"></param>
        /// <param name="chrRom">CHR ROM, or null to use CHR RAM</param>
        /// <param name="mirroring"></param>
        public NROM(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring = NametableMirroring.Horizontal)
        {
            NametableMirroring = mirroring;
            _useChrRam = chrRom == null;

            //Assign first 16k of ROM
            Array.Copy(prgRom, 0, _prgRom, 0, prgRom.Length);

            //If it's less than 16k, just mirror it to the second bank
            if (prgRom.Length <= 0x4000)
                Array.Copy(prgRom, 0, _prgRom, 0x4000, prgRom.Length);

            //Setup PPU ROM
            if (chrRom != null)
                Array.Copy(chrRom, 0, _chrRom, 0, chrRom.Length);
        }

        /// <summary>
        ///     Reads one byte from the specified bank, at the specified offset
        /// </summary>
        /// <param name="memoryType"></param>
        /// <param name="offset"></param>
        /// <returns></returns>
        public byte ReadByte(int offset)
        {
            //CHR ROM
            if (offset < 0x2000)
                return _chrRom[offset];

            //PPU Interceptors (Read)
            if (offset <= 0x3FFF)
                return ReadInterceptors.TryGetValue(offset, out currentReadInterceptor)
                    ? currentReadInterceptor(offset)
                    : (byte)0x0;

            //Nothing is connected below PRG RAM
            if (offset < 0x6000)
                return ReadOpenBus(offset);

            //PRG RAM
            if (offset <= 0x7FFF)
                return PrgRam[offset - 0x6000];

            //PRG ROM
            if (offset <= 0xFFFF)
                return _prgRom[offset - 0x8000];

            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Maximum value of offset is 0xFFFF");
        }

        /// <summary>
        ///     Writes one byte to the specified bank, at the specified offset
        /// </summary>
        /// <param name="memoryType"></param>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        public void WriteByte(int offset, byte data)
        {
            //CHR ROM ignores writes, CHR RAM doesn't
            if (offset < 0x2000)
            {
                if (_useChrRam)
                    _chrRom[offset] = data;

                return;
            }

            //PPU Interceptors
            if (offset <= 0x3FFF || offset == 0x4014)
            {
                if (!WriteInterceptors.TryGetValue(offset, out currentWriteInterceptor)) return;
                currentWriteInterceptor(offset, data);
                return;
            }

            //Nothing is connected below PRG RAM
            if (offset < 0x6000)
                return;

            //PRG RAM
            if (offset <= 0x7FFF)
            {
                PrgRam[offset - 0x6000] = data;
                return;
            }

            //PRG ROM ignores writes
            if (offset <= 0xFFFF)
                return;

            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Maximum value of offset is 0xFFFF");
        }
    }
}
