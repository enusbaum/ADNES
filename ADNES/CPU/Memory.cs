using System;
using ADNES.Cartridge.Mappers;
using ADNES.Controller;

namespace ADNES.CPU
{
    /// <summary>
    ///     NES CPU Memory
    ///
    ///     We use this to handle the CPU specific memory map
    ///     https://wiki.nesdev.com/w/index.php/CPU_memory_map
    /// </summary>
    internal class Memory(IMapper memoryMapper, IController controller1, IController controller2, APU.Core apu)
    {
        /// <summary>
        ///    Internal CPU RAM (2kb)
        /// </summary>
        private readonly byte[] _internalRam = new byte[2048];

        /// <summary>
        ///     Nothing drives the data bus when the CPU reads something that isn't connected, so it gets the last value that was
        ///     on it. For the registers at $4000 that's the upper half of their address, which was read as part of the instruction.
        ///
        ///     https://www.nesdev.org/wiki/Open_bus_behavior
        /// </summary>
        private const byte OpenBus = 0x40;

        /// <summary>
        ///     Invoked before accessing anything that affects (or is affected by) the PPU or APU, so they can catch up with the CPU
        /// </summary>
        public Action Synchronize { get; set; }

        /// <summary>
        ///     Whether the last access was a write, during which the CPU can't be halted
        /// </summary>
        public bool IsWriting { get; private set; }

        /// <summary>
        ///     Reads a single byte from the specified offset in the memory address space
        /// </summary>
        /// <param name="offset"></param>
        /// <returns></returns>
        public byte ReadByte(int offset)
        {
            IsWriting = false;

            //The address bus is 16 bits wide, so anything past the end wraps around
            offset &= 0xFFFF;

            //2KB internal RAM (+ mirrors)
            if (offset < 0x2000) 
                return _internalRam[offset % 0x800];

            //NES PPU Registers (Repeats every 8 bytes)
            if (offset <= 0x3FFF)
            {
                Synchronize?.Invoke();
                return memoryMapper.ReadByte(0x2000 + offset % 8);
            }

            //APU Status, its other registers can only be written to
            if (offset == 0x4015)
            {
                Synchronize?.Invoke();
                return apu.ReadStatus();
            }

            //Controllers, which are only connected to the lowest bits
            if (offset == 0x4016)
                return (byte)(OpenBus | controller1.ReadController());
            if (offset == 0x4017)
                return (byte)(OpenBus | controller2.ReadController());

            //Write-only registers, followed by functionality that is normally disabled
            if (offset <= 0x401F)
                return OpenBus;

            //Mapper registers, which can tell what the PPU is doing
            if (offset <= 0x5FFF)
                Synchronize?.Invoke();

            //Cartridge space: PRG ROM, PRG RAM, and mapper registers
            return memoryMapper.ReadByte(offset);
        }

        /// <summary>
        ///     Write the specified byte to the offset in the memory address space
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        public void WriteByte(int offset, byte data)
        {
            IsWriting = true;

            //The address bus is 16 bits wide, so anything past the end wraps around
            offset &= 0xFFFF;

            //2KB internal RAM (+ mirrors)
            if (offset < 0x2000)
            {
                _internalRam[offset % 0x800] = data;
                return;
            }

            //NES PPU Registers (repeats every 8 bytes and OAM register)
            if (offset <= 0x3FFF)
            {
                Synchronize?.Invoke();
                memoryMapper.WriteByte(0x2000 + (offset % 8), data);
                return;
            }

            //OAM DMA
            if (offset == 0x4014)
            {
                Synchronize?.Invoke();
                memoryMapper.WriteByte(offset, data);
                return;
            }

            //Controllers, which share this signal. Writes to $4017 are for the APU.
            if (offset == 0x4016)
            {
                controller1.SignalController(data);
                controller2.SignalController(data);
                return;
            }

            //APU Registers, followed by functionality that is normally disabled
            if (offset <= 0x401F)
            {
                Synchronize?.Invoke();
                apu.Write(offset, data);
                return;
            }

            //Cartridge space: PRG ROM, PRG RAM, and mapper registers, which can switch the CHR bank or nametable mirroring
            Synchronize?.Invoke();
            memoryMapper.WriteByte(offset, data);
        }

        /// <summary>
        ///     Write the specified byte in the cycle right after another write to the same offset, which the cartridge might
        ///     treat differently
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="data"></param>
        public void WriteConsecutiveByte(int offset, byte data)
        {
            offset &= 0xFFFF;

            if (offset >= 0x4020)
                memoryMapper.WriteConsecutiveByte(offset, data);
            else
                WriteByte(offset, data);
        }
    }
}
