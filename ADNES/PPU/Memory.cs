using System;
using System.Runtime.CompilerServices;
using ADNES.Cartridge.Mappers;

namespace ADNES.PPU
{
    /// <summary>
    ///     PPU Internal Memory
    ///
    ///     In addition to accessing the CHR ROM via the mapper, the PPU itself has 2K RAM
    ///     and 32 bytes of Palette RAM. Some cartridges add another 2K RAM.
    /// </summary>
    internal class Memory
    {
        private readonly IMapper _memoryMapper;
        private readonly byte[] _ppuVram;
        private readonly byte[] _paletteMemory;

        internal Memory(IMapper memoryMapper)
        {
            _memoryMapper = memoryMapper;
            _ppuVram = new byte[4096];
            _paletteMemory = new byte[32];
        }

        /// <summary>
        ///     Resets the memory back to startup state
        /// </summary>
        public void Reset()
        {
            Array.Clear(_ppuVram, 0, _ppuVram.Length);
            Array.Clear(_paletteMemory, 0, _paletteMemory.Length);
        }

        public byte ReadByte(int offset)
        {
            return offset switch
            {
                // Palette RAM
                >= 0x3F00 and <= 0x3FFF => _paletteMemory[GetPaletteRamOffsetIndex(offset)],
                // CHR (ROM or RAM) pattern tables
                < 0x2000 => _memoryMapper.ReadByte(offset),
                // Nametables in VRAM, which the cartridge decides the arrangement of
                <= 0x3EFF => _memoryMapper.ReadNametable(offset, _ppuVram),
                _ => throw new Exception($"Invalid PPU Memory Read at address: {offset:X4}")
            };
        }

        /// <summary>
        ///     Write a byte of memory to the specified address.
        /// </summary>
        /// <param name="offset">the address to write to</param>
        /// <param name="data">the byte to write to the specified address</param>
        public void WriteByte(int offset, byte data)
        {
            switch (offset)
            {
                case < 0x2000:
                    _memoryMapper.WriteByte(offset, data);
                    return;
                // Nametables in VRAM
                case <= 0x3EFF:
                    _memoryMapper.WriteNametable(offset, data, _ppuVram);
                    return;
                // Palette RAM addresses
                case <= 0x3FFF:
                    // Palette RAM is only 6 bits wide
                    _paletteMemory[GetPaletteRamOffsetIndex(offset)] = (byte)(data & 0x3F);
                    return;
                default:
                    throw new Exception($"Invalid PPU Memory Write at address: {offset:X4}");
            }
        }

        /// <summary>
        ///     Given a palette RAM address ($3F00-$3FFF), return the index in
        ///     palette RAM that it corresponds to.
        /// </summary>
        /// <returns>Offset in our 32-byte non-mirrored Palette RAM</returns>
        /// <param name="offset">Offset in Palette RAM</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetPaletteRamOffsetIndex(int offset)
        {
            var index = (offset - 0x3F00) % 32;

            // Mirror $3F10, $3F14, $3F18, $3F1C to $3F00, $3F14, $3F08 $3F0C
            if (index >= 16 && (index - 16) % 4 == 0) return index - 16;

            return index;
        }
    }
}
