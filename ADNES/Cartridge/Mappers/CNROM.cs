using System;
using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 3 (CNROM)
    ///
    ///     More Info: https://wiki.nesdev.com/w/index.php/CNROM
    /// </summary>
    internal class CNROM : MapperBase, IMapper
    {
        /// <summary>
        ///     PRG ROM
        ///
        ///     32KB Capacity
        /// </summary>
        private readonly byte[] _prgRom = new byte[0x8000];

        /// <summary>
        ///     CHR ROM
        ///
        ///     32KB Capacity, 8K Switchable Window
        ///
        ///     Some cartridges made after the NES was discontinued have up to 2MB
        /// </summary>
        private readonly byte[] _chrRom;

        /// <summary>
        ///     Cartridges without CHR ROM have CHR RAM instead, which can be written to
        /// </summary>
        private readonly bool _useChrRam;

        /// <summary>
        ///     Offset of our Switched Bank in CHR ROM
        /// </summary>
        private int _chrRomOffset;

        public NametableMirroring NametableMirroring { get; set; }

        public CNROM(byte[] prgRom, byte[] chrRom, bool useChrRam, NametableMirroring nametableMirroring)
        {
            _chrRom = chrRom;
            _useChrRam = useChrRam;
            NametableMirroring = nametableMirroring;

            //Copy over all of PRG ROM (16KB or 32KB)
            Array.Copy(prgRom, 0, _prgRom, 0, prgRom.Length);

            //If it was only 16KB, go ahead and mirror the second 16KB
            if (prgRom.Length <= 0x4000)
                Array.Copy(prgRom, 0, _prgRom, 0x4000, prgRom.Length);
        }

        /// <summary>
        ///     Reads one byte from the specified bank, at the specified offset
        /// </summary>
        /// <param name="memoryType"></param>
        /// <param name="offset"></param>
        /// <returns></returns>
        public byte ReadByte(int offset)
        {
            // CHR ROM
            if (offset < 0x2000)
                return _chrRom[_chrRomOffset + offset];

            //PPU Registers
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

            //Fixed PRG ROM
            if (offset <= 0xFFFF)
                return _prgRom[offset - 0x8000];

            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Maximum value of offset is 0xFFFF");
        }

        /// <summary>
        ///     Writes one byte to the specified bank, at the specified offset
        ///
        ///     CHR Bank Switching is handled at $8000->$FFFF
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
                    _chrRom[_chrRomOffset + offset] = data;

                return;
            }

            //PPU Registers
            if (offset <= 0x3FFF || offset == 0x4014)
            {
                if (WriteInterceptors.TryGetValue(offset, out currentWriteInterceptor))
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

            //CHR Bank Select
            if (offset <= 0xFFFF)
            {
                //Bits beyond the size of the ROM aren't connected, so the bank number wraps
                _chrRomOffset = data * 0x2000 % _chrRom.Length;
                return;
            }

            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Maximum value of offset is 0xFFFF");
        }


    }
}
