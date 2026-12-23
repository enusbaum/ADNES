using System;
using System.Collections.Generic;
using ADNES.Cartridge.Mappers.Enums;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     Base Class for Mappers, which is everything that cartridges have in common
    ///
    ///     The CPU can only address 32KB of PRG ROM and the PPU only 8KB of CHR ROM. Mappers allow for larger games by dividing
    ///     both into banks, and connecting some of those to windows in the address space. Games choose the banks by writing to
    ///     ROM, which reaches the registers of the mapper instead. Those registers are what's different about each mapper.
    ///
    ///     More Info: https://www.nesdev.org/wiki/Mapper
    /// </summary>
    internal abstract class MapperBase : IMapper
    {
        protected const int KB = 1024;

        //Interceptor Delegates
        public delegate byte ReadInterceptor(int offset);
        public delegate void WriteInterceptor(int offset, byte value);

        //Dictionary of Interceptors
        protected readonly Dictionary<int, ReadInterceptor> ReadInterceptors = new Dictionary<int, ReadInterceptor>();
        protected readonly Dictionary<int, WriteInterceptor> WriteInterceptors = new Dictionary<int, WriteInterceptor>();

        /// <summary>
        ///     The smallest window that any mapper has for PRG ROM. Larger ones are a few of these next to each other.
        /// </summary>
        private const int PrgWindowSize = 8 * KB;

        /// <summary>
        ///     The smallest window that any mapper has for CHR
        /// </summary>
        private const int ChrWindowSize = 1 * KB;

        protected const int NametableSize = 1 * KB;

        /// <summary>
        ///     The program, read by the CPU
        /// </summary>
        private readonly byte[] _prgRom;

        /// <summary>
        ///     Offset in PRG ROM that each window at $8000-$FFFF is connected to
        /// </summary>
        private readonly int[] _prgOffsets = new int[4];

        /// <summary>
        ///     The graphics, read by the PPU. These are either in ROM or in RAM that the game copies them to.
        /// </summary>
        private readonly byte[] _chr;

        /// <summary>
        ///     Offset in CHR that each window at $0000-$1FFF is connected to
        /// </summary>
        private readonly int[] _chrOffsets = new int[8];

        private readonly bool _isChrRam;

        /// <summary>
        ///     PRG RAM, connected at $6000-$7FFF
        ///
        ///     Not every cartridge has it, but the iNES header doesn't reliably say which ones do. The format says to assume 8KB.
        ///
        ///     More Info: https://www.nesdev.org/wiki/INES#Flags_8
        /// </summary>
        private readonly byte[] _prgRam = new byte[8 * KB];

        /// <summary>
        ///     Some mappers can disconnect PRG RAM, which protects saved games while the console is turned off
        /// </summary>
        protected bool IsPrgRamEnabled { get; set; } = true;

        public NametableMirroring NametableMirroring { get; set; }

        public virtual bool IRQ => false;

        /// <summary>
        ///     Connects the first banks, which is all there is to the simplest cartridges
        /// </summary>
        /// <param name="prgRom">PRG ROM</param>
        /// <param name="chrRom">CHR ROM, or null if the cartridge has 8KB of CHR RAM instead</param>
        /// <param name="mirroring">Nametable mirroring, which mappers might be able to change</param>
        protected MapperBase(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring)
        {
            _prgRom = prgRom;
            _isChrRam = chrRom == null;
            _chr = chrRom ?? new byte[8 * KB];
            NametableMirroring = mirroring;

            SwitchPRG(0x8000, 32 * KB, 0);
            SwitchCHR(0x0000, 8 * KB, 0);
        }

        /// <summary>
        ///     Reads one byte from the cartridge, or from a PPU register
        /// </summary>
        /// <param name="offset"></param>
        /// <returns></returns>
        public virtual byte ReadByte(int offset) => offset switch
        {
            < 0x2000 => ReadCHR(offset),
            <= 0x3FFF => ReadInterceptors.TryGetValue(offset, out var readInterceptor) ? readInterceptor(offset) : (byte)0x00,
            //Nothing is connected below PRG RAM
            < 0x6000 => ReadOpenBus(offset),
            <= 0x7FFF => IsPrgRamEnabled ? _prgRam[offset - 0x6000] : ReadOpenBus(offset),
            <= 0xFFFF => ReadPRG(offset),
            _ => throw new ArgumentOutOfRangeException(nameof(offset), offset, "Maximum value of offset is 0xFFFF")
        };

        /// <summary>
        ///     Writes one byte to the cartridge, or to a PPU register
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        public virtual void WriteByte(int offset, byte data)
        {
            switch (offset)
            {
                case < 0x2000:
                    WriteCHR(offset, data);
                    return;
                case <= 0x3FFF or 0x4014:
                    if (WriteInterceptors.TryGetValue(offset, out var writeInterceptor))
                        writeInterceptor(offset, data);
                    return;
                //Nothing is connected below PRG RAM
                case < 0x6000:
                    return;
                case <= 0x7FFF:
                    if (IsPrgRamEnabled)
                        _prgRam[offset - 0x6000] = data;
                    return;
                case <= 0xFFFF:
                    WriteRegister(offset, data);
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(offset), offset, "Maximum value of offset is 0xFFFF");
            }
        }

        public virtual void WriteConsecutiveByte(int offset, byte data) => WriteByte(offset, data);

        public virtual void WatchPPUAddress(int address, bool isRead, long cycle) { }

        public virtual byte ReadNametable(int address, byte[] vram) => vram[GetVRAMOffset(address)];

        public virtual void WriteNametable(int address, byte data, byte[] vram) => vram[GetVRAMOffset(address)] = data;

        /// <summary>
        ///     Finds the part of VRAM that a nametable address is connected to
        ///
        ///     https://www.nesdev.org/wiki/Mirroring#Nametable_Mirroring
        /// </summary>
        /// <param name="address"></param>
        /// <returns></returns>
        private int GetVRAMOffset(int address)
        {
            //$3000-$3EFF are the same nametables again
            var nametable = address / NametableSize % 4;

            var page = NametableMirroring switch
            {
                NametableMirroring.Horizontal => nametable / 2,
                NametableMirroring.Vertical => nametable % 2,
                NametableMirroring.SingleLower => 0,
                NametableMirroring.SingleUpper => 1,
                NametableMirroring.FourScreen => nametable,
                _ => throw new ArgumentOutOfRangeException()
            };

            return page * NametableSize + address % NametableSize;
        }

        /// <summary>
        ///     Writes to $8000-$FFFF, which don't change PRG ROM but do reach the registers of the mapper
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        protected virtual void WriteRegister(int offset, byte data) { }

        /// <summary>
        ///     Reads from the PRG ROM that's connected to $8000-$FFFF
        /// </summary>
        /// <param name="offset"></param>
        /// <returns></returns>
        private byte ReadPRG(int offset)
        {
            offset -= 0x8000;
            return _prgRom[_prgOffsets[offset / PrgWindowSize] + offset % PrgWindowSize];
        }

        /// <summary>
        ///     Reads from the CHR that's connected to $0000-$1FFF
        /// </summary>
        /// <param name="offset"></param>
        /// <returns></returns>
        protected virtual byte ReadCHR(int offset) => _chr[_chrOffsets[offset / ChrWindowSize] + offset % ChrWindowSize];

        /// <summary>
        ///     Writes to $0000-$1FFF, which CHR ROM ignores
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        private void WriteCHR(int offset, byte data)
        {
            if (_isChrRam)
                _chr[_chrOffsets[offset / ChrWindowSize] + offset % ChrWindowSize] = data;
        }

        /// <summary>
        ///     Connects a bank of PRG ROM
        /// </summary>
        /// <param name="address">First address of the window that it's connected to</param>
        /// <param name="size">Size of both the window and the bank</param>
        /// <param name="bank">Number of the bank, counting in banks of this size. Those below 0 count back from the end of the ROM.</param>
        protected void SwitchPRG(int address, int size, int bank) =>
            Switch(_prgOffsets, (address - 0x8000) / PrgWindowSize, PrgWindowSize, size, bank, _prgRom.Length);

        /// <summary>
        ///     Connects a bank of CHR, in the same way as <see cref="SwitchPRG" />
        /// </summary>
        /// <param name="address"></param>
        /// <param name="size"></param>
        /// <param name="bank"></param>
        protected void SwitchCHR(int address, int size, int bank) =>
            Switch(_chrOffsets, address / ChrWindowSize, ChrWindowSize, size, bank, _chr.Length);

        private static void Switch(int[] offsets, int firstWindow, int windowSize, int bankSize, int bank, int memorySize)
        {
            for (var i = 0; i < bankSize / windowSize; i++)
            {
                //Bits beyond the size of the memory aren't connected, so the bank numbers wrap
                var offset = (bank * bankSize + i * windowSize) % memorySize;
                offsets[firstWindow + i] = offset < 0 ? offset + memorySize : offset;
            }
        }

        /// <summary>
        ///     Registers a Read Interceptor at the specified offset
        /// </summary>
        /// <param name="readInterceptor"></param>
        /// <param name="offset"></param>
        public void RegisterReadInterceptor(ReadInterceptor readInterceptor, int offset)
        {
            ReadInterceptors.Add(offset, readInterceptor);
        }

        /// <summary>
        ///     Registers a Read Interceptor at the specified offset range
        /// </summary>
        /// <param name="readInterceptor"></param>
        /// <param name="offsetStart"></param>
        /// <param name="offsetEnd"></param>
        public void RegisterReadInterceptor(ReadInterceptor readInterceptor, int offsetStart, int offsetEnd)
        {
            for (var i = offsetStart; i <= offsetEnd; i++)
                RegisterReadInterceptor(readInterceptor, i);
        }

        /// <summary>
        ///     Registers a Write Interceptor at the specified offset
        /// </summary>
        /// <param name="writeInterceptor"></param>
        /// <param name="offset"></param>
        public void RegisterWriteInterceptor(WriteInterceptor writeInterceptor, int offset)
        {
            WriteInterceptors.Add(offset, writeInterceptor);
        }

        /// <summary>
        ///     Registers a Write Interceptor at the specified offset range
        /// </summary>
        /// <param name="writeInterceptor"></param>
        /// <param name="offsetStart"></param>
        /// <param name="offsetEnd"></param>
        public void RegisterWriteInterceptor(WriteInterceptor writeInterceptor, int offsetStart, int offsetEnd)
        {
            for (var i = offsetStart; i <= offsetEnd; i++)
                RegisterWriteInterceptor(writeInterceptor, i);
        }

        /// <summary>
        ///     Value read from an address that has nothing connected to it
        ///
        ///     Nothing changes the data bus, so the CPU reads the byte that is still on it. This is the last byte of the
        ///     instruction, which is the upper half of the address.
        ///
        ///     More Info: https://www.nesdev.org/wiki/Open_bus_behavior
        /// </summary>
        /// <param name="offset"></param>
        /// <returns></returns>
        protected static byte ReadOpenBus(int offset) => (byte)(offset >> 8);
    }
}
