using System;

namespace ADNES.PPU
{
    /// <summary>
    ///     Finds the sprites on the next scanline while the current one is being drawn
    ///
    ///     Object Attribute Memory (OAM) holds 64 sprites of 4 bytes each: Y position, tile, attributes and X position. Those
    ///     on the scanline are copied to a second, smaller memory known as secondary OAM, which has room for 8.
    ///
    ///     https://www.nesdev.org/wiki/PPU_sprite_evaluation
    /// </summary>
    internal class SpriteEvaluation
    {
        public const int MaxSprites = 8;
        private const int BytesPerSprite = 4;

        /// <summary>
        ///     The sprites that were found, followed by those that are unused
        /// </summary>
        private readonly byte[] _secondaryOAM = new byte[MaxSprites * BytesPerSprite];

        /// <summary>
        ///     Number of sprites that were found, up to 8
        /// </summary>
        public int Count { get; private set; }

        /// <summary>
        ///     Set if the first sprite in OAM is one of those that were found, which makes it the first one here as well
        /// </summary>
        public bool FoundSpriteZero { get; private set; }

        private int _startAddress;
        private int _address;
        private int _bytesLeftToCopy;

        /// <summary>
        ///     Starts over without any sprites
        /// </summary>
        /// <param name="oamAddress">Address in OAM of the first sprite to check</param>
        public void Start(byte oamAddress)
        {
            _startAddress = oamAddress;
            _address = oamAddress;
            _bytesLeftToCopy = 0;
            Count = 0;
            FoundSpriteZero = false;
            Array.Fill(_secondaryOAM, (byte)0xFF);
        }

        /// <summary>
        ///     Returns the 4 bytes of one of the sprites that were found, or $FF for each of them if there are fewer than that
        /// </summary>
        /// <param name="index">0-7</param>
        public ReadOnlySpan<byte> GetSprite(int index) => _secondaryOAM.AsSpan(index * BytesPerSprite, BytesPerSprite);

        /// <summary>
        ///     Reads the next byte from OAM, which takes the PPU two cycles
        /// </summary>
        /// <param name="oam">Object Attribute Memory</param>
        /// <param name="scanline">Scanline to find sprites for</param>
        /// <param name="spriteHeight">8 or 16</param>
        /// <returns>True if there are more than 8 sprites on the scanline, known as sprite overflow</returns>
        public bool Step(byte[] oam, int scanline, int spriteHeight)
        {
            //All of the sprites have been checked
            if (_address >= oam.Length)
                return false;

            var value = oam[_address];

            if (_bytesLeftToCopy > 0)
            {
                CopyByte(value);
                return false;
            }

            //The value is the Y position of a sprite
            var isOnScanline = scanline >= value && scanline < value + spriteHeight;

            if (Count < MaxSprites)
            {
                if (isOnScanline)
                {
                    FoundSpriteZero |= _address == _startAddress;
                    _bytesLeftToCopy = BytesPerSprite;
                    CopyByte(value);
                }
                else
                {
                    _address += BytesPerSprite;
                }

                return false;
            }

            if (isOnScanline)
            {
                _address = oam.Length;
                return true;
            }

            //The PPU has a bug here: it moves to the next sprite, but also to the next of its 4 bytes. From now on it treats tiles,
            //attributes and X positions as if they were Y positions, so it misses some sprites and finds others that aren't there.
            var nextByte = (_address + 1) % BytesPerSprite;
            _address = _address / BytesPerSprite * BytesPerSprite + BytesPerSprite + nextByte;
            return false;
        }

        private void CopyByte(byte value)
        {
            _secondaryOAM[Count * BytesPerSprite + BytesPerSprite - _bytesLeftToCopy] = value;
            _address++;
            _bytesLeftToCopy--;

            if (_bytesLeftToCopy == 0)
                Count++;
        }
    }
}
