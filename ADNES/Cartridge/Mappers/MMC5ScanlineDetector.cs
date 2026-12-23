namespace ADNES.Cartridge.Mappers
{
    /// <summary>
    ///     The part of the MMC5 that works out what the PPU is drawing
    ///
    ///     The PPU doesn't tell, but it does the same 170 reads on every scanline: 4 for each of the background tiles (its number,
    ///     its attributes and two halves of its pattern) and as many for each sprite. The MMC5 only has to find out where a scanline
    ///     starts, and then counts the reads.
    ///
    ///     More Info: https://www.nesdev.org/wiki/MMC5#Scanline_Detection_and_Scanline_IRQ
    /// </summary>
    internal class MMC5ScanlineDetector
    {
        private const int ReadsPerTile = 4;

        //A scanline starts with its third tile, because the first two were already read at the end of the previous one
        private const int FirstTile = 2;
        private const int FirstSpriteRead = 32 * ReadsPerTile;
        private const int FirstReadOfNextScanline = FirstSpriteRead + 8 * ReadsPerTile;

        //The last two reads aren't used by the PPU for anything
        private const int ReadsPerScanline = FirstReadOfNextScanline + 2 * ReadsPerTile + 2;

        /// <summary>
        ///     Number of the current read in the scanline
        /// </summary>
        private int _read;

        private int _lastAddress;
        private int _repeatedReads;
        private int _scanline;
        private bool _isIRQPending;

        /// <summary>
        ///     Is the picture being drawn?
        /// </summary>
        public bool IsInFrame { get; private set; }

        /// <summary>
        ///     Scanline that the IRQ is signaled at. There is none at scanline 0.
        /// </summary>
        public byte IRQScanline { get; set; }

        public bool IsIRQEnabled { get; set; }

        public bool IRQ => _isIRQPending && IsIRQEnabled;

        public bool IsReadingSprites => IsInFrame && _read is >= FirstSpriteRead and < FirstReadOfNextScanline;

        public bool IsReadingBackground => IsInFrame && !IsReadingSprites;

        /// <summary>
        ///     Is this the first of the four reads for a tile, which is its number?
        /// </summary>
        public bool IsStartOfTile => _read % ReadsPerTile == 0;

        /// <summary>
        ///     Column on the screen of the background tile that's being read
        /// </summary>
        public int Column => _read < FirstReadOfNextScanline
            ? FirstTile + _read / ReadsPerTile
            : (_read - FirstReadOfNextScanline) / ReadsPerTile;

        /// <summary>
        ///     Scanline on the screen of the background tile that's being read
        ///
        ///     A scanline is only detected at its second read, so the first one belongs to the next scanline as well
        /// </summary>
        public int Scanline => _read is 0 or >= FirstReadOfNextScanline ? _scanline + 1 : _scanline;

        /// <summary>
        ///     Follows the reads of the PPU
        ///
        ///     Each scanline ends with two reads of the same address, and the next one starts with a third. Nothing else reads an
        ///     address three times in a row.
        /// </summary>
        /// <param name="address"></param>
        /// <param name="isRead">Is the PPU reading? If not, it has stopped drawing.</param>
        public void WatchPPUAddress(int address, bool isRead)
        {
            if (!isRead)
            {
                LeaveFrame();
                return;
            }

            if (_repeatedReads == 2)
                StartScanline();
            else
                _read = (_read + 1) % ReadsPerScanline;

            _repeatedReads = address == _lastAddress ? _repeatedReads + 1 : 0;
            _lastAddress = address;
        }

        private void StartScanline()
        {
            _read = 1;
            _repeatedReads = 0;

            if (!IsInFrame)
            {
                IsInFrame = true;
                _scanline = 0;
                _isIRQPending = false;
                return;
            }

            _scanline++;
            if (_scanline == IRQScanline)
                _isIRQPending = true;
        }

        /// <summary>
        ///     Reads the status register, which acknowledges the IRQ
        /// </summary>
        /// <returns>Bit 7 is set if the scanline was reached, bit 6 while the picture is drawn</returns>
        public byte ReadStatus()
        {
            var status = (_isIRQPending ? 0x80 : 0) | (IsInFrame ? 0x40 : 0);
            _isIRQPending = false;
            return (byte)status;
        }

        /// <summary>
        ///     Starts over, because the CPU is about to handle an NMI
        /// </summary>
        public void Reset()
        {
            LeaveFrame();
            _isIRQPending = false;
        }

        private void LeaveFrame()
        {
            IsInFrame = false;
            _repeatedReads = 0;
        }
    }
}
