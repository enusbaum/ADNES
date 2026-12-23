using ADNES.Cartridge.Mappers.Enums;
using ADNES.Common.Extensions;

namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     NES Mapper 5 (MMC5)
    ///
    ///     PRG ROM: 8KB, 16KB or 32KB switchable, up to 1MB
    ///     PRG RAM: 8KB switchable, up to 64KB, which can also take the place of ROM
    ///     CHR ROM: 1KB, 2KB, 4KB or 8KB switchable, up to 1MB
    ///
    ///     The most capable mapper that Nintendo made. It also has 1KB of RAM of its own (ExRAM), and changes what the PPU reads
    ///     while it's drawing:
    ///         - Each nametable can come from VRAM, from ExRAM, or be filled with a single tile
    ///         - Background and sprites can use different banks
    ///         - Every background tile can have its own bank and palette (extended attributes)
    ///         - Part of the screen can show something else (split screen)
    ///
    ///     Its extra sound channels are left out, because only the Japanese Famicom plays the sound of cartridges.
    ///
    ///     More Info: https://www.nesdev.org/wiki/MMC5
    /// </summary>
    internal class MMC5 : MapperBase
    {
        /// <summary>
        ///     What ExRAM is used for
        /// </summary>
        private enum ExRAMMode
        {
            Nametable = 0,
            ExtendedAttributes = 1,
            CPU = 2,
            CPUReadOnly = 3
        }

        /// <summary>
        ///     Where a nametable comes from
        /// </summary>
        private enum NametableSource
        {
            LowerVRAM = 0,
            UpperVRAM = 1,
            ExRAM = 2,
            Fill = 3
        }

        /// <summary>
        ///     Position of the attributes in a nametable, which come after the 30 rows of 32 tiles
        /// </summary>
        private const int AttributeOffset = 30 * 32;

        private readonly MMC5ScanlineDetector _scanlineDetector = new();

        //PRG
        private const int PrgBankSize = 8 * KB;
        private readonly byte[] _prgRam = new byte[64 * KB];
        private readonly bool[] _isPrgRamUnlocked = new bool[2];
        private int _prgMode = 3;

        /// <summary>
        ///     The selected banks. Bit 7 is set for ROM, only the last one is known to start as anything in particular.
        /// </summary>
        private readonly byte[] _prgBanks = [0x80, 0x80, 0x80, 0xFF];

        /// <summary>
        ///     Offset in PRG RAM that each 8KB window at $6000-$DFFF is connected to, or null if it's connected to ROM instead
        /// </summary>
        private readonly int?[] _prgRamOffsets = [0, null, null, null];

        //CHR
        private readonly int[] _spriteBanks = [0, 1, 2, 3, 4, 5, 6, 7];
        private readonly int[] _backgroundBanks = [0, 1, 2, 3];
        private int _chrMode = 3;
        private int _upperBankBits;
        private bool _isTallSprites;
        private bool _isBackgroundSelectedLast;

        /// <summary>
        ///     4KB bank of the current background tile, or null if it uses the same banks as the others
        /// </summary>
        private int? _tileBank;

        //Nametables
        private readonly byte[] _exRam = new byte[1 * KB];
        private readonly NametableSource[] _nametables = new NametableSource[4];
        private ExRAMMode _exRamMode;
        private byte _fillTile;
        private byte _fillAttributes;

        /// <summary>
        ///     Position of the current background tile in its nametable, which is also where its extended attributes are
        /// </summary>
        private int _tileOffset;

        //Split Screen
        private bool _isSplitEnabled;
        private bool _isSplitOnRight;
        private int _splitColumn;
        private byte _splitScroll;
        private byte _splitBank;

        //Multiplier
        private byte _multiplicand = 0xFF;
        private byte _multiplier = 0xFF;

        public override bool IRQ => _scanlineDetector.IRQ;

        public MMC5(byte[] prgRom, byte[] chrRom, NametableMirroring mirroring) : base(prgRom, chrRom, mirroring)
        {
            SwitchPRGBanks();
            SwitchCHRBanks();
        }

        public override byte ReadByte(int offset)
        {
            switch (offset)
            {
                case 0x5204:
                    return _scanlineDetector.ReadStatus();
                case 0x5205:
                    return (byte)(_multiplicand * _multiplier);
                case 0x5206:
                    return (byte)(_multiplicand * _multiplier >> 8);
                case >= 0x5C00 and <= 0x5FFF when !IsExRAMUsedByPPU:
                    return _exRam[offset - 0x5C00];
                case >= 0x6000 and <= 0xDFFF when _prgRamOffsets[(offset - 0x6000) / PrgBankSize] is { } ramOffset:
                    return _prgRam[ramOffset + offset % PrgBankSize];
                case 0xFFFA or 0xFFFB:
                    //The CPU only reads the NMI vector once the picture is done
                    _scanlineDetector.Reset();
                    SwitchCHRBanks();
                    break;
            }

            return base.ReadByte(offset);
        }

        public override void WriteByte(int offset, byte data)
        {
            switch (offset)
            {
                case 0x2000:
                    //Meant for the PPU, but this is how the MMC5 knows the size of the sprites
                    _isTallSprites = data.IsBitSet(5);
                    SwitchCHRBanks();
                    break;
                case >= 0x5000 and <= 0x5BFF:
                    WriteControlRegister(offset, data);
                    return;
                case >= 0x5C00 and <= 0x5FFF:
                    WriteExRAM(offset - 0x5C00, data);
                    return;
                case >= 0x6000 and <= 0xDFFF:
                    if (_isPrgRamUnlocked[0] && _isPrgRamUnlocked[1] &&
                        _prgRamOffsets[(offset - 0x6000) / PrgBankSize] is { } ramOffset)
                        _prgRam[ramOffset + offset % PrgBankSize] = data;
                    return;
            }

            base.WriteByte(offset, data);
        }

        private void WriteControlRegister(int offset, byte data)
        {
            switch (offset)
            {
                case 0x5100:
                    _prgMode = data & 0x03;
                    SwitchPRGBanks();
                    break;
                case 0x5101:
                    _chrMode = data & 0x03;
                    SwitchCHRBanks();
                    break;
                //Both need their own value, so that a crashing game is unlikely to damage a saved one
                case 0x5102:
                    _isPrgRamUnlocked[0] = (data & 0x03) == 0b10;
                    break;
                case 0x5103:
                    _isPrgRamUnlocked[1] = (data & 0x03) == 0b01;
                    break;
                case 0x5104:
                    _exRamMode = (ExRAMMode)(data & 0x03);
                    break;
                case 0x5105:
                    for (var i = 0; i < 4; i++)
                        _nametables[i] = (NametableSource)(data >> i * 2 & 0x03);
                    break;
                case 0x5106:
                    _fillTile = data;
                    break;
                case 0x5107:
                    _fillAttributes = RepeatPalette(data);
                    break;
                case 0x5113:
                    _prgRamOffsets[0] = PRGRAMOffset(data);
                    break;
                case >= 0x5114 and <= 0x5117:
                    _prgBanks[offset - 0x5114] = data;
                    SwitchPRGBanks();
                    break;
                case >= 0x5120 and <= 0x5127:
                    _spriteBanks[offset - 0x5120] = _upperBankBits | data;
                    _isBackgroundSelectedLast = false;
                    SwitchCHRBanks();
                    break;
                case >= 0x5128 and <= 0x512B:
                    _backgroundBanks[offset - 0x5128] = _upperBankBits | data;
                    _isBackgroundSelectedLast = true;
                    SwitchCHRBanks();
                    break;
                case 0x5130:
                    _upperBankBits = (data & 0x03) << 8;
                    break;
                case 0x5200:
                    _isSplitEnabled = data.IsBitSet(7);
                    _isSplitOnRight = data.IsBitSet(6);
                    _splitColumn = data & 0x1F;
                    break;
                case 0x5201:
                    _splitScroll = data;
                    break;
                case 0x5202:
                    _splitBank = data;
                    break;
                case 0x5203:
                    _scanlineDetector.IRQScanline = data;
                    break;
                case 0x5204:
                    _scanlineDetector.IsIRQEnabled = data.IsBitSet(7);
                    break;
                case 0x5205:
                    _multiplicand = data;
                    break;
                case 0x5206:
                    _multiplier = data;
                    break;
            }
        }

        /// <summary>
        ///     Connects the selected banks to $8000-$FFFF
        ///
        ///     A bank that spans multiple windows uses the register of the last one, and starts at a multiple of its size
        /// </summary>
        private void SwitchPRGBanks()
        {
            for (var window = 0; window < 4; window++)
            {
                var windowsPerBank = _prgMode switch
                {
                    0 => 4,
                    1 => 2,
                    2 when window < 2 => 2,
                    _ => 1
                };

                var register = window | windowsPerBank - 1;
                var bank = _prgBanks[register] & ~(windowsPerBank - 1) | window & windowsPerBank - 1;

                //The interrupt vectors are at the end, so that's always ROM
                if (register == 3 || _prgBanks[register].IsBitSet(7))
                {
                    SwitchPRG(0x8000 + window * PrgBankSize, PrgBankSize, bank & 0x7F);
                    if (window < 3)
                        _prgRamOffsets[1 + window] = null;
                }
                else
                {
                    _prgRamOffsets[1 + window] = PRGRAMOffset(bank);
                }
            }
        }

        private static int PRGRAMOffset(int bank) => (bank & 0x07) * PrgBankSize;

        /// <summary>
        ///     Connects the banks that the PPU is about to read from
        ///
        ///     A bank that spans multiple windows uses the register of the last one. There are only half as many registers for the
        ///     background, which both halves share.
        /// </summary>
        private void SwitchCHRBanks()
        {
            if (_tileBank is { } tileBank)
            {
                SwitchCHR(0x0000, 4 * KB, tileBank);
                SwitchCHR(0x1000, 4 * KB, tileBank);
                return;
            }

            var windowsPerBank = 8 >> _chrMode;
            for (var window = 0; window < 8; window += windowsPerBank)
            {
                var register = window | windowsPerBank - 1;
                var bank = IsBackgroundConnected ? _backgroundBanks[register % 4] : _spriteBanks[register];
                SwitchCHR(window * KB, windowsPerBank * KB, bank);
            }
        }

        /// <summary>
        ///     The background only has its own banks along with 8x16 sprites, which can use both of the pattern tables. While the
        ///     PPU isn't drawing, games can read from the banks that they have selected last.
        /// </summary>
        private bool IsBackgroundConnected =>
            _isTallSprites && (_scanlineDetector.IsInFrame ? _scanlineDetector.IsReadingBackground : _isBackgroundSelectedLast);

        public override void WatchPPUAddress(int address, bool isRead, long cycle)
        {
            _scanlineDetector.WatchPPUAddress(address, isRead);

            if (isRead && !_scanlineDetector.IsStartOfTile)
                return;

            _tileBank = null;
            SwitchCHRBanks();
        }

        public override byte ReadNametable(int address, byte[] vram)
        {
            var offset = address % NametableSize;

            if (_scanlineDetector.IsReadingBackground && IsExRAMUsedByPPU)
            {
                if (IsInSplit)
                    return ReadSplit();

                if (_exRamMode == ExRAMMode.ExtendedAttributes)
                {
                    if (!_scanlineDetector.IsStartOfTile)
                        return ReadExtendedAttributes();

                    _tileOffset = offset;
                }
            }

            return _nametables[address / NametableSize % 4] switch
            {
                NametableSource.LowerVRAM => vram[offset],
                NametableSource.UpperVRAM => vram[NametableSize + offset],
                NametableSource.ExRAM => IsExRAMUsedByPPU ? _exRam[offset] : (byte)0,
                _ => offset < AttributeOffset ? _fillTile : _fillAttributes
            };
        }

        public override void WriteNametable(int address, byte data, byte[] vram)
        {
            var offset = address % NametableSize;

            switch (_nametables[address / NametableSize % 4])
            {
                case NametableSource.LowerVRAM:
                    vram[offset] = data;
                    break;
                case NametableSource.UpperVRAM:
                    vram[NametableSize + offset] = data;
                    break;
                case NametableSource.ExRAM when IsExRAMUsedByPPU:
                    _exRam[offset] = data;
                    break;
            }
        }

        /// <summary>
        ///     The CPU and the PPU can't both use ExRAM
        /// </summary>
        private bool IsExRAMUsedByPPU => _exRamMode is ExRAMMode.Nametable or ExRAMMode.ExtendedAttributes;

        private void WriteExRAM(int offset, byte data)
        {
            if (_exRamMode == ExRAMMode.CPUReadOnly)
                return;

            //While the PPU uses it, writing only works when the PPU is drawing
            _exRam[offset] = IsExRAMUsedByPPU && !_scanlineDetector.IsInFrame ? (byte)0 : data;
        }

        /// <summary>
        ///     Reads the attributes that belong to a single tile
        ///
        ///     Bits 6-7 are its palette and bits 0-5 its bank
        ///
        ///     https://www.nesdev.org/wiki/MMC5#Extended_attributes
        /// </summary>
        /// <returns></returns>
        private byte ReadExtendedAttributes()
        {
            var attributes = _exRam[_tileOffset];
            _tileBank = _upperBankBits >> 2 | attributes & 0x3F;
            SwitchCHRBanks();
            return RepeatPalette(attributes >> 6);
        }

        /// <summary>
        ///     Attributes have the palettes of four tiles, and the PPU picks one of them. It doesn't matter which if they're the same.
        /// </summary>
        /// <param name="palette"></param>
        /// <returns></returns>
        private static byte RepeatPalette(int palette) => (byte)((palette & 0x03) * 0b01010101);

        /// <summary>
        ///     Is the current background tile in the part of the screen that shows something else?
        /// </summary>
        private bool IsInSplit =>
            _isSplitEnabled && _scanlineDetector.Column >= _splitColumn == _isSplitOnRight;

        /// <summary>
        ///     Reads a tile of the split screen, or its attributes
        ///
        ///     These come from ExRAM. It can be scrolled vertically, but not horizontally. Which of the 8 rows in the tile gets drawn is
        ///     still up to the PPU, because that's how Nintendo wired the cartridges.
        ///
        ///     https://www.nesdev.org/wiki/MMC5#Vertical_Split_Mode_($5200)
        /// </summary>
        /// <returns></returns>
        private byte ReadSplit()
        {
            //Going past the last row continues at the first, unless it starts there. Then it shows the attributes as if they were tiles.
            var y = _splitScroll + _scanlineDetector.Scanline;
            y %= _splitScroll < 240 ? 240 : 256;

            var row = y / 8;
            var column = _scanlineDetector.Column % 32;

            if (_scanlineDetector.IsStartOfTile)
                return _exRam[row * 32 + column];

            _tileBank = _splitBank;
            SwitchCHRBanks();

            //Each byte is for 4x4 tiles, with two bits for each quarter of those
            var attributes = _exRam[AttributeOffset + row / 4 * 8 + column / 4];
            return RepeatPalette(attributes >> (row / 2 % 2 * 2 + column / 2 % 2) * 2);
        }
    }
}
