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
        void WriteConsecutiveByte(int offset, byte data) => WriteByte(offset, data);

        void RegisterReadInterceptor(MapperBase.ReadInterceptor readInterceptor, int offset);

        void RegisterReadInterceptor(MapperBase.ReadInterceptor readInterceptor, int offsetStart, int offsetEnd);

        void RegisterWriteInterceptor(MapperBase.WriteInterceptor writeInterceptor, int offset);

        void RegisterWriteInterceptor(MapperBase.WriteInterceptor writeInterceptor, int offsetStart, int offsetEnd);

        NametableMirroring NametableMirroring { get; set; }
    }
}
