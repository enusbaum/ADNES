using System;
using System.Runtime.CompilerServices;
using ADNES.Cartridge.Mappers;
using ADNES.Common.Extensions;
using ADNES.PPU.Flags;

namespace ADNES.PPU
{
    /// <summary>
    ///     NES PPU Core
    ///
    ///     Let me come out immediately and say the NES PPU is incredibly convoluted
    ///     due to the limitations of the hardware at the time. Hats off to the
    ///     original designers for actually making this work.
    ///
    ///     That being said, because of the original design the code itself it a
    ///     a little convoluted as a result. I've done my best to make it readable
    ///     and reuse simple routines from other emulators to make it as easy to
    ///     follow as I could.
    ///
    ///     For more information on the NES Picture Processing Unit:
    ///     https://wiki.nesdev.com/w/index.php/PPU
    /// </summary>
    internal class Core
    {
        public delegate byte[] DMAWriteDelegate(byte[] oam, int oamAddress, int offset);

        //Internal Registers
        private byte _X; // Fine X scroll (3 bits)
        private byte _writeOrderToggle;
        private byte _frameOrderToggle;

        //PPU Registers
        //More Info: https://wiki.nesdev.com/w/index.php/PPU_registers
        private byte _registerPPUCTRL;
        private byte _registerPPUMASK;
        private byte _registerPPUSTATUS;
        private byte _registerOAMADDR;
        private int _registerPPUADDR;
        private int _registerPPUSCROLL;
        private byte _registerPPUDATABuffer;
        private readonly OpenBus _openBus = new();

        /// <summary>
        ///     Represents the four PPU Shift Registers as one value
        ///
        ///     2*16-bit shift registers+2*8-bit shift registers
        ///
        ///     More Info: https://wiki.nesdev.com/w/index.php/PPU_rendering#Preface
        /// </summary>
        private ulong _tileShiftRegister;

        //Latches
        //More Info: https://wiki.nesdev.com/w/index.php/PPU_rendering#Cycles_1-256
        private byte _nameTableByte;
        private byte _attributeTableByte;
        private byte _tileDataLow;
        private byte _tileDataHigh;

        // OAM / Sprite rendering
        private byte[] _oamData;
        private readonly SpriteEvaluation _spriteEvaluation = new();
        private readonly Sprite[] _sprites = new Sprite[SpriteEvaluation.MaxSprites]; //Sprites on the current scanline
        private int _spriteCount;
        private byte _spritePatternLow;

        //Constants
        //https://wiki.nesdev.com/w/index.php/PPU_rendering
        private const int MaxCycles = 340;
        private const int MaxScanline = 261;

        /// <summary>
        ///     The PPU address bus is 14 bits wide. PPUADDR holds more than that because it's also used to track scrolling
        /// </summary>
        private const int VRAMAddressMask = 0x3FFF;

        /// <summary>
        ///     Signals that there is a frame in the buffer ready for rendering
        /// </summary>
        public bool FrameReady;

        /// <summary>
        ///     Frame buffer holding 240x256 rendered frame, where a pixel is a color with the emphasis bits above it
        /// </summary>
        public readonly ushort[] FrameBuffer = new ushort[Emulator.Height * Emulator.Width];

        //Internal Counters
        private int _currentCycle;
        private int _currentScanline;
        private int _scanLineState;
        private int _cycleState;
        public long Cycles;

        /// <summary>
        ///     Set when the last cycle of the prerender scanline is going to be skipped
        /// </summary>
        private bool _skipLastCycle;

        /// <summary>
        ///     Set when PPUSTATUS is read right before the Vertical Blank flag would be, which keeps it from being set
        /// </summary>
        private bool _suppressVerticalBlank;

        /// <summary>
        ///     NMI signal to the CPU, which is on for as long as NMI is enabled and the Vertical Blank flag is set
        ///
        ///     The CPU takes an NMI each time this turns on
        ///
        ///     https://wiki.nesdev.com/w/index.php/NMI
        /// </summary>
        public bool NMI => _registerPPUSTATUS.IsFlagSet(PPUStatusFlags.VerticalBlankStarted) &&
                           _registerPPUCTRL.IsFlagSet(PPUCtrlFlags.NMIEnabled);

        /// <summary>
        ///     Set while the PPU is reading the tiles of a frame
        /// </summary>
        private bool IsRendering => (_currentScanline < 240 || _currentScanline == MaxScanline) &&
                                    (_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowSprites) ||
                                     _registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowBackground));

        private readonly IMapper _memoryMapper;

        /// <summary>
        ///     PPU Memory Space
        /// </summary>
        public Memory PPUMemory;

        /// <summary>
        ///     PPU Constructor
        /// </summary>
        /// <param name="memoryMapper">Cartridge Memory Mapper - Used to access CHR memory</param>
        /// <param name="dmaWriteDelegate">DMA Write Delegate - Invoked to copy data from CPU memory to the OAM buffer</param>
        internal Core(IMapper memoryMapper, DMAWriteDelegate dmaWriteDelegate)
        {
            //Declare the things
            _oamData = new byte[256];

            _memoryMapper = memoryMapper;
            PPUMemory = new Memory(memoryMapper);

            //Set Everything to a startup state
            Reset();

            //These memory addresses are mapped on the CPU addressing range, so
            //the CPU memory controller will handle the mirroring index

            //PPUCTRL ($2000, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                //Update Register
                _registerPPUCTRL = value;

                //Cache the new value here
                _registerPPUSCROLL = (_registerPPUSCROLL & 0xF3FF) | ((value & 0x03) << 10);
            }, 0x2000);

            //PPUMASK ($2001, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                _registerPPUMASK = value;
                ShowPPUADDR();
            }, 0x2001);

            //PPUSTATUS ($2002, READ)
            memoryMapper.RegisterReadInterceptor(delegate
            {
                var output = _registerPPUSTATUS;
                _registerPPUSTATUS = _registerPPUSTATUS.RemoveFlag(PPUStatusFlags.VerticalBlankStarted);
                _writeOrderToggle = 0;

                //The flag is set on the next cycle, but reading it now prevents that
                //https://wiki.nesdev.com/w/index.php/PPU_frame_timing#VBL_Flag_Timing
                if (_currentScanline == 241 && _currentCycle == 0)
                    _suppressVerticalBlank = true;

                return ReadBus(output, 0xE0);

            }, 0x2002);

            //OAMADDR ($2003, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                _registerOAMADDR = value;
            }, 0x2003);

            //OAMDATA ($2004, READ)
            memoryMapper.RegisterReadInterceptor(delegate
            {
                //Bits 2-4 of a sprite's attributes (the third of its 4 bytes) don't exist in memory
                //https://www.nesdev.org/wiki/PPU_OAM#Byte_2_-_Attributes
                var isAttributes = _registerOAMADDR % 4 == 2;

                return ReadBus((byte)(_oamData[_registerOAMADDR] & (isAttributes ? 0xE3 : 0xFF)), 0xFF);
            }, 0x2004);

            //OAMDATA ($2004, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                //When data is written to the Data register, we buffer it our our array here
                _oamData[_registerOAMADDR] = value;
                _registerOAMADDR++;

            }, 0x2004);

            //PPUSCROLL ($2005, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                //Update Local Values
                if (_writeOrderToggle == 0)
                {
                    _registerPPUSCROLL = (_registerPPUSCROLL & 0xFFE0) | (value >> 3);
                    _X = (byte) (value & 0x07);
                    _writeOrderToggle = 1;
                }
                else
                {
                    _registerPPUSCROLL &= 0xC1F;
                    _registerPPUSCROLL |= (value & 0x07) << 12; // CBA
                    _registerPPUSCROLL |= (value & 0xF8) << 2; // HG FED
                    _writeOrderToggle = 0;
                }
            }, 0x2005);

            //PPUADDR ($2006, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                //The address only changes once both halves have been written
                if (_writeOrderToggle == 0)
                {
                    _registerPPUSCROLL = (_registerPPUSCROLL & 0x00FF) | ((value & 0x3F) << 8);
                    _writeOrderToggle = 1;
                }
                else
                {
                    _registerPPUSCROLL = (_registerPPUSCROLL & 0xFF00) | value;
                    _registerPPUADDR = _registerPPUSCROLL;
                    _writeOrderToggle = 0;
                    ShowPPUADDR();
                }
            }, 0x2006);

            //PPUDATA ($2007, READ)
            memoryMapper.RegisterReadInterceptor(delegate
            {
                var address = _registerPPUADDR & VRAMAddressMask;
                byte data;
                byte connectedBits;

                // Buffered read emulation
                // https://wiki.nesdev.com/w/index.php/PPU_registers#The_PPUDATA_read_buffer_.28post-fetch.29
                if (address < 0x3F00)
                {
                    data = _registerPPUDATABuffer;
                    connectedBits = 0xFF;
                    _registerPPUDATABuffer = PPUMemory.ReadByte(address);
                }
                else
                {
                    //Palettes are inside the PPU, so they don't need the buffer. It gets the nametable behind them instead.
                    data = ReadPalette(address);
                    connectedBits = 0x3F;
                    _registerPPUDATABuffer = PPUMemory.ReadByte(address - 0x1000);
                }

                IncrementPPUADDR();

                return ReadBus(data, connectedBits);

            }, 0x2007);

            //PPUDATA ($2007, WRITE)
            memoryMapper.RegisterWriteInterceptor(delegate(int offset, byte value)
            {
                WriteBus(value);

                PPUMemory.WriteByte(_registerPPUADDR & VRAMAddressMask, value);

                IncrementPPUADDR();

            }, 0x2007);

            //PPUSTATUS can only be read, so writing to it has no effect besides leaving the value on the bus
            memoryMapper.RegisterWriteInterceptor((_, value) => WriteBus(value), 0x2002);

            //These can only be written, so reading them returns what's on the bus
            foreach (var register in (int[])[0x2000, 0x2001, 0x2003, 0x2005, 0x2006])
                memoryMapper.RegisterReadInterceptor(_ => ReadBus(0, 0x00), register);

            //OAMDMA ($4014, WRITE)
            memoryMapper.RegisterWriteInterceptor(
                delegate(int offset, byte value)
                {
                    _oamData = dmaWriteDelegate(_oamData, _registerOAMADDR, value << 8);
                }, 0x4014);
        }

        /// <summary>
        ///     Resets the PPU and internal values to a startup state
        /// </summary>
        public void Reset()
        {
            //Clear the Buffers
            Array.Clear(FrameBuffer, 0, FrameBuffer.Length);
            Array.Clear(_oamData, 0, _oamData.Length);
            _spriteEvaluation.Start(0);
            _spriteCount = 0;

            //Clear PPU Memory
            PPUMemory.Reset();

            //Reset the Registers
            _registerPPUCTRL = 0;
            _registerPPUMASK = 0;
            _registerPPUSTATUS = 0;
            _registerOAMADDR = 0;
            _registerPPUADDR = 0;
            _registerPPUSCROLL = 0;
            _registerPPUDATABuffer = 0;
            _suppressVerticalBlank = false;

            //Set Startup Status
            _registerPPUSTATUS |= PPUStatusFlags.VerticalBlankStarted;
            _currentCycle = 340;
            _currentScanline = 240;
        }

        /// <summary>
        ///     Ticks the PPU for one cycle
        /// </summary>
        public void Tick()
        {
            UpdateInternalCounters();

            //---------------------------------
            // Set our Current Scan Line Status
            // Only Lines 0 to 239 are visible
            //---------------------------------
            if (_currentScanline < 240)
                _scanLineState = ScanLineStateFlags.Visible;
            else if (_currentScanline > 240)
            {
                _scanLineState = ScanLineStateFlags.VBlank;
                if (_currentScanline == 261)
                    _scanLineState |= ScanLineStateFlags.PreRender;

            }
            else if (_currentScanline == 240)
                _scanLineState = ScanLineStateFlags.PostRender;

            //---------------------------------
            // Set our current Cycle State
            //---------------------------------
            _cycleState = CycleStateFlags.Default;
            if (_currentCycle > 0 && _currentCycle <= 256)
            {
                _cycleState |= CycleStateFlags.Visible;

                //Reset NMIOccurred on Prerender of Scanline 1
                if (_currentCycle == 1 && _scanLineState.IsFlagSet(ScanLineStateFlags.PreRender))
                {
                    _registerPPUSTATUS = _registerPPUSTATUS.RemoveFlag(PPUStatusFlags.VerticalBlankStarted);
                    _registerPPUSTATUS = _registerPPUSTATUS.RemoveFlag(PPUStatusFlags.SpriteOverflow);
                    _registerPPUSTATUS = _registerPPUSTATUS.RemoveFlag(PPUStatusFlags.SpriteZeroHit);
                }
            }
            else if (_currentCycle >= 321 && _currentCycle <= 336)
                _cycleState |= CycleStateFlags.Prefetch;

            if (_cycleState.IsFlagSet(CycleStateFlags.Visible) || _cycleState.IsFlagSet(CycleStateFlags.Prefetch))
                _cycleState |= CycleStateFlags.Fetch;

            //The PPU is done with this frame, so it stops using the address bus
            if (_currentScanline == 240 && _currentCycle == 0)
                ShowPPUADDR();

            //------------------------------------
            // If we're not rendering anything this cycle, show the backdrop color and we're done for now
            //
            // PPUADDR replaces the backdrop with the color it points to, if it's pointing to one
            // https://www.nesdev.org/wiki/PPU_palettes#Backdrop_override
            //------------------------------------
            if (!_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowSprites) &&
                !_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowBackground))
            {
                if (_scanLineState.IsFlagSet(ScanLineStateFlags.Visible) && _cycleState.IsFlagSet(CycleStateFlags.Visible))
                    DrawPixel(ReadPalette(Math.Max(0x3F00, _registerPPUADDR & VRAMAddressMask)));

                return;
            }

            //Find the Sprites on the next scanline during cycles 65-256, then load them
            if (_scanLineState.IsFlagSet(ScanLineStateFlags.Visible))
                EvaluateSprites();
            if (_currentCycle is >= 257 and <= 320 &&
                (_scanLineState.IsFlagSet(ScanLineStateFlags.Visible) ||
                 _scanLineState.IsFlagSet(ScanLineStateFlags.PreRender)))
                LoadSprites();

            //Time to render a Pixel?
            if (_scanLineState.IsFlagSet(ScanLineStateFlags.Visible) && _cycleState.IsFlagSet(CycleStateFlags.Visible))
                RenderPixel();

            // Read rendering data into internal latches and update _tileShiftReg
            // with those latches every 8 cycles
            // https://wiki.nesdev.com/w/images/d/d1/Ntsc_timing.png
            // https://wiki.nesdev.com/w/index.php/PPU_rendering#Visible_scanlines_.280-239.29
            if (_cycleState.IsFlagSet(CycleStateFlags.Fetch) &&
                (_scanLineState.IsFlagSet(ScanLineStateFlags.Visible) ||
                 _scanLineState.IsFlagSet(ScanLineStateFlags.PreRender)))
            {
                _tileShiftRegister >>= 4;
                switch (_currentCycle % 8)
                {
                    //Reload shift registers
                    case 0:
                        StoreTileData();
                        IncrementX();
                        if (_currentCycle == 256) IncrementY();
                        break;
                    //Nametable byte
                    case 1:
                        _nameTableByte = ReadNametable();
                        break;
                    //Attribute table byte
                    case 3:
                        _attributeTableByte =
                            ReadVRAM(0x23C0 | (_registerPPUADDR & 0x0C00) |
                                     ((_registerPPUADDR >> 4) & 0x38) | ((_registerPPUADDR >> 2) & 0x07));
                        break;
                    //Pattern table tile low
                    case 5:
                        var patternTableTileLowBase =
                            _registerPPUCTRL.IsFlagSet(PPUCtrlFlags.BackgroundPatternTableAddress)
                                ? 0x1000
                                : 0x0000;
                        var patternTableTileLowAddress = patternTableTileLowBase + _nameTableByte * 16 + FineY();
                        _tileDataLow = ReadVRAM(patternTableTileLowAddress);
                        break;
                    //Pattern table tile high(+8 bytes from pattern table tile low)
                    case 7:
                        var patternTableTileHighBase =
                            _registerPPUCTRL.IsFlagSet(PPUCtrlFlags.BackgroundPatternTableAddress)
                                ? 0x1000
                                : 0x0000;
                        var patternTableTileHighAddress = patternTableTileHighBase + _nameTableByte * 16 + FineY() + 8;
                        _tileDataHigh = ReadVRAM(patternTableTileHighAddress);
                        break;
                }
            }

            //The scanline ends with two more reads that aren't used for anything
            if (_currentCycle is 337 or 339 && IsRendering)
                ReadNametable();

            // OAMADDR is set to 0 during each of ticks 257-320 (the sprite tile loading interval) of the pre-render and visible scanlines 
            if (_currentCycle > 257 && _currentCycle <= 320 &&
                (_scanLineState.IsFlagSet(ScanLineStateFlags.PreRender) ||
                 _scanLineState.IsFlagSet(ScanLineStateFlags.Visible))) _registerOAMADDR = 0;

            // Copy horizontal position data from t to v on _cycle 257 of each scanline if rendering enabled
            if (_currentCycle == 257 && (_scanLineState.IsFlagSet(ScanLineStateFlags.Visible) ||
                                         _scanLineState.IsFlagSet(ScanLineStateFlags.PreRender)))
                _registerPPUADDR = (_registerPPUADDR & 0x7BE0) | (_registerPPUSCROLL & 0x041F);

            // Copy vertical position data from t to v repeatedly from cycle 280 to 304 (if rendering is enabled)
            if (_currentCycle >= 280 && _currentCycle <= 304 && _currentScanline == 261)
                _registerPPUADDR = (_registerPPUADDR & 0x041F) | (_registerPPUSCROLL & 0x7BE0);
        }

        /// <summary>
        ///     Reads from the cartridge or a nametable, which share a bus
        /// </summary>
        /// <param name="address"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte ReadVRAM(int address)
        {
            _memoryMapper.WatchPPUAddress(address, isRead: true, Cycles);
            return PPUMemory.ReadByte(address);
        }

        /// <summary>
        ///     Reads the number of the background tile that PPUADDR is at
        /// </summary>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte ReadNametable() => ReadVRAM(0x2000 | (_registerPPUADDR & 0x0FFF));

        /// <summary>
        ///     Puts PPUADDR on the bus, which is where it is whenever the PPU doesn't need the bus to render
        /// </summary>
        private void ShowPPUADDR()
        {
            if (!IsRendering)
                _memoryMapper.WatchPPUAddress(_registerPPUADDR & VRAMAddressMask, isRead: false, Cycles);
        }

        /// <summary>
        ///     Moves PPUADDR to the next byte after PPUDATA was accessed, or to the next row of tiles
        /// </summary>
        private void IncrementPPUADDR()
        {
            _registerPPUADDR += _registerPPUCTRL.IsFlagSet(PPUCtrlFlags.VRAMAddressIncrement) ? 32 : 1;
            ShowPPUADDR();
        }

        /// <summary>
        ///     Looks for the Sprites on the next scanline, checking a byte of OAM every two cycles
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EvaluateSprites()
        {
            if (_currentCycle == 65)
                _spriteEvaluation.Start(_registerOAMADDR);
            else if (_currentCycle is > 65 and <= 256 && _currentCycle % 2 == 0 &&
                     _spriteEvaluation.Step(_oamData, _currentScanline, SpriteHeight()))
                _registerPPUSTATUS |= PPUStatusFlags.SpriteOverflow;
        }

        /// <summary>
        ///     Loads the Sprites that were found for the next scanline, which takes 8 cycles for each of them
        ///
        ///     It always loads 8, even if there are fewer. Those aren't drawn, but some cartridges depend on the reads to know
        ///     which part of the scanline the PPU is at.
        ///
        ///     https://www.nesdev.org/wiki/PPU_rendering#Cycles_257-320
        /// </summary>
        private void LoadSprites()
        {
            if (_currentCycle == 257)
                _spriteCount = 0;

            var index = (_currentCycle - 257) / 8;

            switch (_currentCycle % 8)
            {
                //The PPU treats this as if it were the background, but doesn't use what it reads from the nametable
                case 1:
                case 3:
                    ReadNametable();
                    break;
                case 5:
                    _spritePatternLow = ReadVRAM(SpritePatternAddress(index));
                    break;
                //The second half of the pattern is 8 bytes after the first
                case 7:
                    var data = _spriteEvaluation.GetSprite(index);
                    _sprites[index] = new Sprite(data[3], data[2], _spritePatternLow, ReadVRAM(SpritePatternAddress(index) + 8),
                        index == 0 && _spriteEvaluation.FoundSpriteZero);

                    if (index < _spriteEvaluation.Count)
                        _spriteCount++;
                    break;
            }

            //None are found on the pre-render scanline, so there are never any on the first one
            if (_currentCycle == 320)
                _spriteEvaluation.Start(0);
        }

        /// <summary>
        ///     Finds the row of a Sprite's tile that's on the next scanline
        ///
        ///     https://www.nesdev.org/wiki/PPU_pattern_tables
        /// </summary>
        /// <param name="index">Index of the Sprite in secondary OAM</param>
        private int SpritePatternAddress(int index)
        {
            var data = _spriteEvaluation.GetSprite(index);
            var (y, tile, attributes) = (data[0], data[1], data[2]);

            // The height is a power of 2, so this wraps the row for unused sprites that aren't on the scanline
            var height = SpriteHeight();
            var row = (_currentScanline - y) & (height - 1);
            if ((attributes & Sprite.FlipVertically) != 0)
                row = height - 1 - row;

            // The table of 8x8 sprites is selected in PPUCTRL, while 8x16 sprites use bit 0 of the tile
            bool isTable1;
            if (height == 8)
            {
                isTable1 = _registerPPUCTRL.IsFlagSet(PPUCtrlFlags.SpriteTableAddress);
            }
            else
            {
                isTable1 = (tile & 1) == 1;
                tile &= 0xFE;

                // The bottom half is the next tile, which starts 16 bytes after the first one
                if (row >= 8)
                    row += 8;
            }

            return (isTable1 ? 0x1000 : 0x0000) + tile * 16 + row;
        }

        /// <summary>
        ///     Sprites are either 8x8 or 8x16
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int SpriteHeight() => _registerPPUCTRL.IsFlagSet(PPUCtrlFlags.SpriteSize) ? 16 : 8;

        /// <summary>
        ///     Updates current Cycle counter and fires events based off of
        ///     the current cycle/scanline or register values
        /// </summary>
        private void UpdateInternalCounters()
        {
            Cycles++;

            // The Vertical Blank flag is set on cycle 1 of scanline 241, which we're about to move to
            if (_currentScanline == 241 && _currentCycle == 0)
            {
                if (!_suppressVerticalBlank)
                    _registerPPUSTATUS |= PPUStatusFlags.VerticalBlankStarted;

                _suppressVerticalBlank = false;
            }

            // Skip last cycle of prerender scanline on odd frames if rendering is enabled. PPUMASK takes a few cycles to
            // have an effect, so enabling or disabling it after cycle 337 is too late to change this.
            if (_currentScanline == MaxScanline && _currentCycle == 337)
            {
                _skipLastCycle = _frameOrderToggle == 1 &&
                                 (_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowSprites) ||
                                  _registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowBackground));
            }
            else if (_currentScanline == MaxScanline && _currentCycle == 339 && _skipLastCycle)
            {
                _frameOrderToggle ^= 1;
                _currentScanline = 0;
                _currentCycle = 0;
                FrameReady = true;
                return;
            }

            _currentCycle++;

            // Reset cycle (and scanline if scanline == 260)
            // Also set to next frame if at end of last _scanline
            if (_currentCycle > MaxCycles)
            {
                if (_currentScanline == MaxScanline) // Last scanline, reset to upper left corner
                {
                    _frameOrderToggle ^= 1;
                    _currentScanline = 0;
                    _currentCycle = 0;
                    FrameReady = true;
                }
                else // Not on last scanline
                {
                    _currentCycle = 0;
                    _currentScanline++;
                }
            }
        }

        /// <summary>
        ///     Renders a Pixel to the Frame Buffer
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void RenderPixel()
        {
            // Both hold the palette and color number, where color number 0 is transparent
            var backgroundPixel = GetBackgroundPixelData();
            var spritePixel = GetSpritePixelData(out var sprite);
            var isBackgroundVisible = (backgroundPixel & 0x03) != 0;
            var isSpriteVisible = (spritePixel & 0x03) != 0;

            // Set sprite zero hit flag, which hardware never does on the last pixel of the scanline (X = 255)
            if (isBackgroundVisible && isSpriteVisible && sprite.IsSpriteZero && _currentCycle != 256)
                _registerPPUSTATUS |= PPUStatusFlags.SpriteZeroHit;

            // The background covers the sprite if it's behind it
            var isSpriteCovered = isBackgroundVisible && sprite.IsBehindBackground;
            var color = isSpriteVisible && !isSpriteCovered
                ? LookupSpriteColor(spritePixel)
                : LookupBackgroundColor(backgroundPixel);

            DrawPixel(color);
        }

        /// <summary>
        ///     Writes the pixel of the current cycle to the Frame Buffer
        ///
        ///     The color emphasis bits of PPUMASK don't change the color itself, but how the PPU sends it to the television. They
        ///     go along with every pixel, because games can change them at any moment.
        ///
        ///     https://www.nesdev.org/wiki/Colour_emphasis
        /// </summary>
        /// <param name="color">6-bit color, which leaves bits 6-8 for the emphasis of red, green and blue</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void DrawPixel(byte color)
        {
            var emphasis = (_registerPPUMASK & PPUMaskFlags.Emphasis) << 1;
            FrameBuffer[_currentScanline * 256 + (_currentCycle - 1)] = (ushort)(emphasis | color);
        }

        /// <summary>
        ///     Gets the color of the background Pixel (if one is being rendered)
        /// </summary>
        /// <param name="data">Palette (2 bits) and color number (2 bits). Color 0 of every palette is the backdrop.</param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte LookupBackgroundColor(byte data) => ReadPalette((data & 0x3) == 0 ? 0x3F00 : 0x3F00 + data);

        /// <summary>
        ///     Gets the color of the pixel in the current Sprite we are rendering
        /// </summary>
        /// <param name="data">Palette (2 bits) and color number (2 bits). Color 0 is transparent, so it's never looked up.</param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte LookupSpriteColor(byte data) => ReadPalette(0x3F10 + data);

        /// <summary>
        ///     Reads a color from palette memory
        ///
        ///     The upper 2 bits of a color are its brightness and the lower 4 its hue. Greyscale mode drops the hue, which
        ///     leaves the greys in the first column of the palette.
        ///
        ///     https://www.nesdev.org/wiki/PPU_registers#Color_control
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte ReadPalette(int address)
        {
            var color = PPUMemory.ReadByte(address);
            return _registerPPUMASK.IsFlagSet(PPUMaskFlags.Greyscale) ? (byte)(color & 0x30) : color;
        }

        /// <summary>
        ///     Gets the Pixel info for the current sprite at the current cycle
        ///
        ///     Returns 0x0 if there is no sprite at this cycle
        /// </summary>
        /// <param name="sprite">Sprite that the Pixel belongs to</param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte GetSpritePixelData(out Sprite sprite)
        {
            var xPos = _currentCycle - 1;
            sprite = default;

            //Bail if the PPUMASK flags are set to not show sprites
            if (!_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowSprites)) return 0;
            if (!_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowSpritesInLeftMost) && xPos < 8) return 0;

            // The first sprite with a visible pixel is in front of the others
            for (var i = 0; i < _spriteCount; i++)
            {
                var pixel = _sprites[i].GetPixel(xPos);
                if ((pixel & 0x03) == 0) continue;

                sprite = _sprites[i];
                return pixel;
            }

            //No Sprite to Render
            return 0x0;
        }

        /// <summary>
        ///     Stores the read tile data into the PPU shift registers
        /// </summary>
        private void StoreTileData()
        {
            var palette = (_attributeTableByte >> ((CoarseX() & 0x2) | ((CoarseY() & 0x2) << 1))) & 0x3;

            // Upper 32 bits to add to _tileShiftReg
            ulong data = 0;

            for (var i = 0; i < 8; i++)
            {
                // Get color number
                var loColorBit = (_tileDataLow >> (7 - i)) & 1;
                var hiColorBit = (_tileDataHigh >> (7 - i)) & 1;
                var colorNum = (hiColorBit << 1) | (loColorBit & 0x03);

                // Add palette number
                var fullPixelData = (((palette << 2) | colorNum) & 0xF);

                data |= (uint) (fullPixelData << (4 * i));
            }

            _tileShiftRegister &= 0xFFFFFFFF;
            _tileShiftRegister |= data << 32;
        }

        /// <summary>
        ///     The coarse X component of _registerPPUADDR needs to be incremented when the next tile is reached
        ///
        ///     Bits 0-4 are incremented, with overflow toggling bit 10. This means that bits 0-4 count from
        ///     0 to 31 across a single nametable, and bit 10 selects the current nametable horizontally.
        ///
        ///     More Info: https://wiki.nesdev.com/w/index.php/PPU_scrolling#Coarse_X_increment
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void IncrementX()
        {
            if ((_registerPPUADDR & 0x001F) == 31)
            {
                _registerPPUADDR &= ~0x001F; // Coarse X = 0
                _registerPPUADDR ^= 0x0400; // Switch horizontal nametable
            }
            else
            {
                _registerPPUADDR++; // Increment Coarse X
            }
        }


        /// <summary>
        ///     If rendering is enabled, fine Y is incremented at dot 256 of each scanline, overflowing to coarse Y,
        ///     and finally adjusted to wrap among the nametables vertically.
        ///
        ///     Bits 12-14 are fine Y. Bits 5-9 are coarse Y. Bit 11 selects the vertical nametable.
        ///
        ///     More Info: https://wiki.nesdev.com/w/index.php/PPU_scrolling#Y_increment
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void IncrementY()
        {
            if ((_registerPPUADDR & 0x7000) != 0x7000) // if fine Y < 7
            {
                _registerPPUADDR += 0x1000; // increment fine Y
            }
            else
            {
                _registerPPUADDR &= ~0x7000; // Fine Y = 0
                var y = (_registerPPUADDR & 0x03E0) >> 5; // y = Coarse Y
                switch (y)
                {
                    case 29:
                        y = 0; // coarse Y = 0
                        _registerPPUADDR ^= 0x0800; // switch vertical nametable
                        break;
                    case 31:
                        y = 0; // coarse Y = 0, nametable not switched
                        break;
                    default:
                        y++; // Increment coarse Y
                        break;
                }

                _registerPPUADDR = (_registerPPUADDR & ~0x03E0) | (y << 5); // Put coarse Y back into v
            }
        }

        /// <summary>
        ///     Retrieves the background pixel from the Tile Shift Register
        /// </summary>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte GetBackgroundPixelData()
        {
            if (!_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowBackground)) return 0;
            if (!_registerPPUMASK.IsFlagSet(PPUMaskFlags.ShowBackgroundInLeftMost) && (_currentCycle - 1) < 8) return 0;
            return (byte) ((_tileShiftRegister >> (_X * 4)) & 0xF);
        }

        /*---------------------------
         * Tile & Attribute Fetching
         *---------------------------
         *
         * NN 1111 YYY XXX
         * || |||| ||| +++-- high 3 bits of coarse X (x/4)
         * || |||| +++------ high 3 bits of coarse Y (y/4)
         * || ++++---------- attribute offset (960 bytes)
         * ++--------------- nametable select
         */

        /// <summary>
        ///     Retrieve Coarse X
        /// </summary>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int CoarseX() => _registerPPUADDR & 0x1f;

        /// <summary>
        ///     Retrieve Coarse Y
        /// </summary>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int CoarseY() => (_registerPPUADDR >> 5) & 0x1f;

        /// <summary>
        ///     Retrieve Fine Y
        /// </summary>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int FineY() => (_registerPPUADDR >> 12) & 0x7;

        /// <summary>
        ///     Any value written to a register stays on the data bus, no matter which one it is
        /// </summary>
        /// <param name="value"></param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void WriteBus(byte value) => _openBus.Drive(value, 0xFF, Cycles);

        /// <summary>
        ///     Puts the value of a register on the data bus for the CPU to read
        /// </summary>
        /// <param name="value"></param>
        /// <param name="connectedBits">Bits that the register has, the others return what was already on the bus</param>
        /// <returns>Value that the CPU reads</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private byte ReadBus(byte value, byte connectedBits) => _openBus.Drive(value, connectedBits, Cycles);
    }
}
