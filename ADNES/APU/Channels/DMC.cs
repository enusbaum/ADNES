using ADNES.APU.Units;
using ADNES.Common.Extensions;

namespace ADNES.APU.Channels
{
    /// <summary>
    ///     Delta modulation channel (DMC), which plays recorded samples such as drums and voices
    ///
    ///     To save space, each bit of a sample only tells whether the output goes up or down. The channel reads the bytes from
    ///     the cartridge by itself while the game does something else.
    ///
    ///     https://www.nesdev.org/wiki/APU_DMC
    /// </summary>
    internal class DMC
    {
        /// <summary>
        ///     Periods a game can choose from, in CPU cycles
        /// </summary>
        private static readonly int[] Periods =
        [
            428, 380, 340, 320, 286, 254, 226, 214, 190, 160, 142, 128, 106, 84, 72, 54
        ];

        private const int MaximumOutput = 127;
        private const int StepSize = 2;

        private readonly Timer _timer = new() { Period = Periods[0] - 1 };

        private bool _isIRQEnabled;
        private bool _isLooping;

        //Where the next sample is, as the current one continues when a game changes these
        private int _sampleAddress = 0xC000;
        private int _sampleLength = 1;

        private int _bytesLeft;
        private int _cyclesUntilFirstByte;

        /// <summary>
        ///     The byte that's played next, which is read ahead of time
        /// </summary>
        private byte? _nextByte;

        /// <summary>
        ///     The byte that's playing, or null for silence. That takes as long as a byte, so a sample can't start in between.
        /// </summary>
        private byte? _currentByte;

        private int _currentBit;

        /// <summary>
        ///     Current level, from 0 to 127
        /// </summary>
        public int Output { get; private set; }

        /// <summary>
        ///     Requests an interrupt once the last byte of a sample has been read
        /// </summary>
        public bool IRQ { get; private set; }

        /// <summary>
        ///     Whether there are any bytes left to read. The last ones can still be heard after that.
        /// </summary>
        public bool IsPlaying => _bytesLeft > 0;

        /// <summary>
        ///     Set while the channel is waiting for the byte at <see cref="Address" />
        /// </summary>
        public bool NeedsByte => IsPlaying && _nextByte == null && _cyclesUntilFirstByte == 0;

        /// <summary>
        ///     Where the next byte is, in the memory of the CPU
        /// </summary>
        public int Address { get; private set; }

        public DMC()
        {
            //Decides which half of an APU cycle the output changes in, which is the one that memory can be read in
            _timer.Restart();
        }

        /// <summary>
        ///     Handles a write to one of the channel's registers
        /// </summary>
        /// <param name="register">0 to 3, for $4010-$4013</param>
        /// <param name="value"></param>
        public void Write(int register, byte value)
        {
            switch (register)
            {
                case 0:
                    _isIRQEnabled = value.IsBitSet(7);
                    _isLooping = value.IsBitSet(6);
                    _timer.Period = Periods[value & 0x0F] - 1;

                    if (!_isIRQEnabled)
                        AcknowledgeIRQ();
                    break;
                case 1:
                    Output = value & 0x7F;
                    break;
                case 2:
                    _sampleAddress = 0xC000 + value * 64;
                    break;
                case 3:
                    _sampleLength = value * 16 + 1;
                    break;
            }
        }

        /// <summary>
        ///     Starts a sample, unless one is already playing
        /// </summary>
        /// <param name="isOddCycle">Memory can only be read every other CPU cycle, so on an odd one it takes less time</param>
        public void Start(bool isOddCycle)
        {
            if (IsPlaying) return;

            StartOver();
            _cyclesUntilFirstByte = isOddCycle ? 2 : 3;
        }

        /// <summary>
        ///     Ends the sample, except for what was already read
        /// </summary>
        public void Stop() => _bytesLeft = 0;

        /// <summary>
        ///     Ends the request for an interrupt
        /// </summary>
        public void AcknowledgeIRQ() => IRQ = false;

        /// <summary>
        ///     Takes the byte that the channel is waiting for, and moves on to the one after it
        /// </summary>
        /// <param name="value"></param>
        public void Load(byte value)
        {
            _nextByte = value;
            _bytesLeft--;

            //After the end of memory it continues at the start of the game's ROM
            Address = Address == 0xFFFF ? 0x8000 : Address + 1;

            if (IsPlaying) return;

            if (_isLooping)
                StartOver();
            else
                IRQ = _isIRQEnabled;
        }

        /// <summary>
        ///     Advances the sample, which happens every CPU cycle
        /// </summary>
        public void Tick()
        {
            if (_cyclesUntilFirstByte > 0)
                _cyclesUntilFirstByte--;

            if (!_timer.Tick()) return;

            if (_currentByte != null)
                Step(isUp: _currentByte.Value.IsBitSet(_currentBit));

            _currentBit++;
            if (_currentBit < 8) return;

            _currentBit = 0;
            _currentByte = _nextByte;
            _nextByte = null;
        }

        private void StartOver()
        {
            Address = _sampleAddress;
            _bytesLeft = _sampleLength;
        }

        /// <summary>
        ///     Moves the output, which stays where it is if that would take it out of its range
        /// </summary>
        /// <param name="isUp"></param>
        private void Step(bool isUp)
        {
            var output = isUp ? Output + StepSize : Output - StepSize;

            if (output is >= 0 and <= MaximumOutput)
                Output = output;
        }
    }
}
