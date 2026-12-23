using ADNES.Controller.Enums;

namespace ADNES.Controller
{
    /// <summary>
    ///     A Controller, which has one side for the application and one for the console
    /// </summary>
    public interface IController
    {
        /// <summary>
        ///     Presses a button, which stays that way until it's released
        /// </summary>
        /// <param name="button"></param>
        void ButtonPress(Buttons button);

        /// <summary>
        ///     Releases a button
        /// </summary>
        /// <param name="button"></param>
        void ButtonRelease(Buttons button);

        /// <summary>
        ///     Used by the console to tell the controller that it's about to read the buttons
        /// </summary>
        /// <param name="input">Bit 0 is the signal</param>
        void SignalController(byte input);

        /// <summary>
        ///     Used by the console to read the next button
        /// </summary>
        /// <returns>1 if the button is pressed</returns>
        byte ReadController();
    }
}