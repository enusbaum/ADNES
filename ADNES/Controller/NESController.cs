using ADNES.Common.Extensions;
using ADNES.Controller.Enums;

namespace ADNES.Controller
{
    /// <summary>
    ///     Standard NES Controller
    ///
    ///     https://wiki.nesdev.com/w/index.php/Controller_reading
    ///     https://wiki.nesdev.com/w/index.php/Standard_controller
    /// </summary>
    public class NESController : IController
    {
        /// <summary>
        ///     Buttons that are pressed right now
        /// </summary>
        private byte _buttonStates;

        /// <summary>
        ///     Buttons that are left to be read, starting at bit 0
        /// </summary>
        private byte _shiftRegister;

        private bool _isLatching;

        /// <summary>
        ///     Sets the flag for the given button as pressed
        /// </summary>
        /// <param name="button"></param>
        public void ButtonPress(Buttons button)
        {
            _buttonStates |= (byte) button;

        }

        /// <summary>
        ///     Sets the flag for the given button as released
        /// </summary>
        /// <param name="button"></param>
        public void ButtonRelease(Buttons button)
        {
            _buttonStates &= (byte) ~button;
        }

        /// <summary>
        ///     The CPU turns the latch (bit 0) on and off before it reads the buttons
        ///
        ///     The controller copies the state of the buttons for as long as the latch is on, so what's read afterwards is how
        ///     they were at the moment it was turned off
        /// </summary>
        /// <param name="input"></param>
        public void SignalController(byte input)
        {
            var wasLatching = _isLatching;
            _isLatching = input.IsBitSet(0);

            if (wasLatching || _isLatching)
                _shiftRegister = _buttonStates;
        }

        /// <summary>
        ///     Reads the next button state in the sequence: A, B, Select, Start, Up, Down, Left and Right
        /// </summary>
        /// <returns>1 if the button is pressed</returns>
        public byte ReadController()
        {
            //The sequence can't start until the latch is turned off
            if (_isLatching)
                return (byte)(_buttonStates & 1);

            var buttonState = (byte)(_shiftRegister & 1);

            //Any reads after the last button return 1
            _shiftRegister = (byte)((_shiftRegister >> 1) | 0x80);

            return buttonState;
        }
    }
}