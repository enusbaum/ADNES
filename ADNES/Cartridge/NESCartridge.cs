using System;
using ADNES.Cartridge.Flags;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Common.Extensions;

namespace ADNES.Cartridge
{
    /// <summary>
    ///     Class that Represents a NES cartridge by loading an iNES format ROM
    ///
    ///     This class/project will contain the PGR/CHR memory as well as mapper functionality.
    ///     Access to this class is abstracted through the ICartridge interface, which is referenced
    ///     directly by both the CPU and PPU (as in the actual NES)
    ///
    ///     ROM Format: https://wiki.nesdev.com/w/index.php/INES
    /// </summary>
    internal class NESCartridge : ICartridge
    {
        private byte Flags6;
        private byte Flags7;
        private byte[] _prgRom;
        private byte _prgRomBanks;
        private byte[] _chrRom;
        private byte _chrRomBanks;
        private NametableMirroring _nametableMirroring;

        public IMapper MemoryMapper { get; set; }

        /// <summary>
        ///     Constructor
        /// </summary>
        /// <param name="ROM">Byte Array containing the desired iNES ROM to load</param>
        public NESCartridge(ReadOnlySpan<byte> ROM)
        {
            LoadROM(ROM);
        }

        /// <summary>
        ///     Loads the specified iNES ROM
        /// </summary>
        /// <param name="ROM">Byte Array containing the desired iNES ROM to load</param>
        /// <returns>TRUE if load was successful</returns>
        public bool LoadROM(ReadOnlySpan<byte> ROM)
        {
            //Header is 16 bytes

            //PRG Rom starts right after, unless there's a 512 byte trainer (indicated by flags)
            var prgROMOffset = 16;

            //_header == "NES<EOF>"
            if (BitConverter.ToInt32(ROM) != 0x1A53454E)
                throw new Exception("Invalid ROM Header");

            //Setup Memory
            _prgRomBanks = ROM[4];
            var prgROMSize = _prgRomBanks * 16384;

            _chrRomBanks = ROM[5];
            var chrROMSize = _chrRomBanks * 8192;

            //Set Flags6
            Flags6 = ROM[6];

            //Move PGR ROM Start if Trainer Present
            if (Flags6.IsFlagSet(Byte6Flags.TrainerPresent))
                prgROMOffset += 512;

            //Set Initial Mirroring Mode
            if (Flags6.IsFlagSet(Byte6Flags.FourScreenVRAM))
                _nametableMirroring = NametableMirroring.FourScreen;
            else
                _nametableMirroring = Flags6.IsFlagSet(Byte6Flags.VerticalMirroring) ? NametableMirroring.Vertical : NametableMirroring.Horizontal;

            //Set Flags7
            Flags7 = ROM[7];

            //Load PRG ROM
            _prgRom = ROM.Slice(prgROMOffset, prgROMSize).ToArray();

            //Load CHR ROM (if there isn't any, the cartridge has CHR RAM instead)
            _chrRom = _chrRomBanks == 0 ? null : ROM.Slice(prgROMOffset + prgROMSize, chrROMSize).ToArray();

            //Load Proper Mapper
            var mapperNumber = Flags6 >> 4;
            if (IsFlags7Valid(ROM))
                mapperNumber |= Flags7 & 0xF0;

            MemoryMapper = mapperNumber switch
            {
                0 => new NROM(_prgRom, _chrRom, _nametableMirroring),
                1 => new MMC1(_prgRom, _chrRom, _nametableMirroring),
                2 => new UxROM(_prgRom, _chrRom, _nametableMirroring),
                3 => new CNROM(_prgRom, _chrRom, _nametableMirroring),
                4 => new MMC3(_prgRom, _chrRom, _nametableMirroring),
                5 => new MMC5(_prgRom, _chrRom, _nametableMirroring),
                7 => new AxROM(_prgRom, _chrRom),
                9 => new MMC2(_prgRom, _chrRom, _nametableMirroring),
                66 => new GxROM(_prgRom, _chrRom, _nametableMirroring),
                _ => throw new Exception($"Unsupported Mapper: {mapperNumber}")
            };

            return true;
        }

        /// <summary>
        ///     Flags 7 was added to the format later on. Until then some tools wrote text to the unused part of the header (such
        ///     as "DiskDude!"), which isn't part of the mapper number.
        ///
        ///     https://www.nesdev.org/wiki/INES#Variant_comparison
        /// </summary>
        /// <param name="ROM"></param>
        /// <returns></returns>
        private static bool IsFlags7Valid(ReadOnlySpan<byte> ROM)
        {
            return (ROM[7] & 0x0C) switch
            {
                //NES 2.0, which uses the entire header
                0x08 => true,
                //iNES doesn't use the last 4 bytes, so if there's something in them it's text
                0x00 => ROM[12..16].IndexOfAnyExcept((byte)0) == -1,
                _ => false
            };
        }
    }
}
