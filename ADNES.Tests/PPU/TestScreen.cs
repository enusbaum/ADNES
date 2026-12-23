using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.PPU;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     A PPU connected to a cartridge with CHR RAM, along with the steps a game takes to put something on screen
    ///
    ///     The color of each palette entry is its own offset, so a pixel tells which entry was used to draw it. For example,
    ///     $1B is entry $3F1B: color 3 of sprite palette 2.
    /// </summary>
    internal class TestScreen
    {
        //Registers
        public const int PPUCTRL = 0x2000;
        public const int PPUMASK = 0x2001;
        public const int PPUSTATUS = 0x2002;
        public const int OAMADDR = 0x2003;
        public const int OAMDATA = 0x2004;
        public const int PPUSCROLL = 0x2005;
        public const int PPUADDR = 0x2006;
        public const int PPUDATA = 0x2007;

        //PPUCTRL bits
        public const byte IncrementBy32 = 0x04;
        public const byte SpritesFromTable1 = 0x08;
        public const byte BackgroundFromTable1 = 0x10;
        public const byte TallSprites = 0x20;

        //PPUMASK bits
        public const byte Greyscale = 0x01;
        public const byte BackgroundInLeftColumn = 0x02;
        public const byte SpritesInLeftColumn = 0x04;
        public const byte Background = 0x08;
        public const byte Sprites = 0x10;
        public const byte EmphasizeRed = 0x20;
        public const byte EmphasizeGreen = 0x40;
        public const byte EmphasizeBlue = 0x80;
        public const byte Everything = Background | BackgroundInLeftColumn | Sprites | SpritesInLeftColumn;

        //Sprite attribute bits
        public const byte BehindBackground = 0x20;
        public const byte FlipHorizontally = 0x40;
        public const byte FlipVertically = 0x80;

        public const byte Backdrop = 0x00;

        private readonly IMapper _mapper;

        public Core PPU { get; }

        public TestScreen(NametableMirroring mirroring = NametableMirroring.Vertical) : this(new NROM(new byte[1], null, mirroring))
        {
        }

        public TestScreen(IMapper mapper)
        {
            _mapper = mapper;
            PPU = new Core(_mapper, (oam, _, _) => oam);

            for (var i = 0; i < 32; i++)
            {
                //The first color of each sprite palette is shared with the background, so leave those as they are
                if (i < 16 || i % 4 != 0)
                    WriteVRAM(0x3F00 + i, (byte)i);
            }

            //Move all of the sprites below the visible area
            for (var i = 0; i < 64; i++)
                SetSprite(i, 0, 0xFF, 0);
        }

        public void Write(int register, byte value) => _mapper.WriteByte(register, value);

        public byte Read(int register) => _mapper.ReadByte(register);

        public void SetVRAMAddress(int address)
        {
            Read(PPUSTATUS);
            Write(PPUADDR, (byte)(address >> 8));
            Write(PPUADDR, (byte)address);
        }

        public void WriteVRAM(int address, params byte[] data)
        {
            SetVRAMAddress(address);
            foreach (var value in data)
                Write(PPUDATA, value);
        }

        /// <summary>
        ///     Draws an 8x8 tile, where each character is the color (0-3) of a pixel
        /// </summary>
        /// <param name="table">Pattern Table, 0 or 1</param>
        /// <param name="tile">Index of the Tile in the Pattern Table</param>
        /// <param name="rows">Up to 8 rows of 8 pixels, the remaining ones are color 0</param>
        public void SetTile(int table, int tile, params string[] rows)
        {
            var data = new byte[16];
            for (var y = 0; y < rows.Length; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var color = rows[y][x] - '0';
                    data[y] |= (byte)((color & 1) << (7 - x));
                    data[y + 8] |= (byte)((color >> 1) << (7 - x));
                }
            }

            WriteVRAM(table * 0x1000 + tile * 16, data);
        }

        /// <summary>
        ///     Fills an entire 8x8 tile with one color
        /// </summary>
        public void SetSolidTile(int table, int tile, int color)
        {
            var row = new string((char)('0' + color), 8);
            SetTile(table, tile, row, row, row, row, row, row, row, row);
        }

        /// <summary>
        ///     Places a background tile
        /// </summary>
        public void SetBackground(int nametable, int column, int row, byte tile) =>
            WriteVRAM(0x2000 + nametable * 0x400 + row * 32 + column, tile);

        public void SetSprite(int index, byte x, byte y, byte tile, byte attributes = 0)
        {
            Write(OAMADDR, (byte)(index * 4));
            Write(OAMDATA, y);
            Write(OAMDATA, tile);
            Write(OAMDATA, attributes);
            Write(OAMDATA, x);
            Write(OAMADDR, 0);
        }

        /// <summary>
        ///     Renders a frame with the given settings
        /// </summary>
        public void Render(byte mask = Everything, byte control = 0, byte scrollX = 0, byte scrollY = 0)
        {
            Read(PPUSTATUS);
            Write(PPUCTRL, control);
            Write(PPUSCROLL, scrollX);
            Write(PPUSCROLL, scrollY);
            Write(PPUMASK, mask);

            //The scroll position is applied at the end of the first frame
            RunFrame();
            RunFrame();
        }

        public void RunFrame()
        {
            do
            {
                PPU.Tick();
            } while (!PPU.FrameReady);

            PPU.FrameReady = false;
        }

        /// <summary>
        ///     Returns the color of a pixel in the last rendered frame
        /// </summary>
        public ushort Pixel(int x, int y) => PPU.FrameBuffer[y * 256 + x];

        /// <summary>
        ///     Returns a row of 8 pixels in the last rendered frame
        /// </summary>
        public ushort[] Pixels(int x, int y) => PPU.FrameBuffer[(y * 256 + x)..(y * 256 + x + 8)];
    }
}
