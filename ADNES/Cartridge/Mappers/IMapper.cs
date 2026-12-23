using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     Public Interface for ADNES.Cartridge Mappers
    /// </summary>
    internal interface IMapper
    {
        byte ReadByte(int offset);

        void WriteByte(int offset, byte data);

        /// <summary>
        ///     Writes a byte in the CPU cycle right after another write to the same address
        ///
        ///     Instructions that change a value in memory (such as INC) do this: they write the original value back before the new
        ///     one. It makes no difference to most mappers.
        /// </summary>
        void WriteConsecutiveByte(int offset, byte data);

        void RegisterReadInterceptor(MapperBase.ReadInterceptor readInterceptor, int offset);

        void RegisterReadInterceptor(MapperBase.ReadInterceptor readInterceptor, int offsetStart, int offsetEnd);

        void RegisterWriteInterceptor(MapperBase.WriteInterceptor writeInterceptor, int offset);

        void RegisterWriteInterceptor(MapperBase.WriteInterceptor writeInterceptor, int offsetStart, int offsetEnd);

        NametableMirroring NametableMirroring { get; set; }

        /// <summary>
        ///     Reads from a nametable
        ///
        ///     Although VRAM is inside the console, it's the cartridge that decides which part of it is at which address. There
        ///     are four nametables but only enough VRAM for two, so some of them are the same one.
        /// </summary>
        /// <param name="address">$2000-$3EFF</param>
        /// <param name="vram">VRAM of the PPU</param>
        /// <returns></returns>
        byte ReadNametable(int address, byte[] vram);

        /// <summary>
        ///     Writes to a nametable, in the same way as <see cref="ReadNametable" />
        /// </summary>
        void WriteNametable(int address, byte data, byte[] vram);

        /// <summary>
        ///     IRQ signal to the CPU, which stays on until the game acknowledges it
        /// </summary>
        bool IRQ { get; }

        /// <summary>
        ///     Lets the cartridge know which address the PPU has put on the bus
        ///
        ///     The PPU doesn't tell cartridges which scanline it's at, but some can work it out from the addresses
        /// </summary>
        /// <param name="address">$0000-$3FFF</param>
        /// <param name="isRead">Is the PPU reading the tiles of a frame? If not, it's PPUADDR that ended up on the bus.</param>
        /// <param name="cycle">PPU cycle that it happened in</param>
        void WatchPPUAddress(int address, bool isRead, long cycle);
    }
}
