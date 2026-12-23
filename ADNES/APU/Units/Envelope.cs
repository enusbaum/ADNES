using ADNES.Common.Extensions;

namespace ADNES.APU.Units
{
    /// <summary>
    ///     Sets the volume of a channel, which either fades out or stays the same
    ///
    ///     https://www.nesdev.org/wiki/APU_Envelope
    /// </summary>
    internal class Envelope
    {
        private const int Loudest = 15;

        private readonly Timer _timer = new();
        private int _fadingVolume;
        private bool _isConstant;
        private bool _isLooping;
        private bool _isRestarting;

        /// <summary>
        ///     Current volume, from 0 to 15
        /// </summary>
        public int Volume => _isConstant ? _timer.Period : _fadingVolume;

        /// <summary>
        ///     Handles a write to the first register of a channel
        /// </summary>
        /// <param name="value"></param>
        public void Write(byte value)
        {
            _isLooping = value.IsBitSet(5);
            _isConstant = value.IsBitSet(4);

            //These bits are either the constant volume or how slow it fades
            _timer.Period = value & 0x0F;
        }

        /// <summary>
        ///     Starts fading from the loudest volume, at the next tick
        /// </summary>
        public void Restart() => _isRestarting = true;

        /// <summary>
        ///     Advances one quarter frame
        /// </summary>
        public void Tick()
        {
            if (_isRestarting)
            {
                _isRestarting = false;
                _fadingVolume = Loudest;
                _timer.Restart();
                return;
            }

            if (!_timer.Tick()) return;

            if (_fadingVolume > 0)
                _fadingVolume--;
            else if (_isLooping)
                _fadingVolume = Loudest;
        }
    }
}
