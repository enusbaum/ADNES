using ADNES.Controller;
using ADNES.Controller.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.Controller
{
    /// <summary>
    ///     Unit Tests for the standard controller
    ///     https://www.nesdev.org/wiki/Standard_controller
    /// </summary>
    [TestClass]
    public class NESController_Tests
    {
        /// <summary>
        ///     Buttons are read one at a time, always in this order
        /// </summary>
        [TestMethod]
        [DataRow(Buttons.A, 0)]
        [DataRow(Buttons.B, 1)]
        [DataRow(Buttons.Select, 2)]
        [DataRow(Buttons.Start, 3)]
        [DataRow(Buttons.Up, 4)]
        [DataRow(Buttons.Down, 5)]
        [DataRow(Buttons.Left, 6)]
        [DataRow(Buttons.Right, 7)]
        public void ReadController_ReturnsEachButtonInOrder(Buttons button, int position)
        {
            var controller = new NESController();
            controller.ButtonPress(button);

            Latch(controller);

            for (var i = 0; i < 8; i++)
                Assert.AreEqual(i == position ? 1 : 0, controller.ReadController(), $"Read {i}");
        }

        /// <summary>
        ///     Games use this to detect if a controller is connected
        /// </summary>
        [TestMethod]
        public void ReadController_After8Reads_Returns1()
        {
            var controller = new NESController();

            Latch(controller);
            for (var i = 0; i < 8; i++)
                Assert.AreEqual(0, controller.ReadController());

            for (var i = 0; i < 300; i++)
                Assert.AreEqual(1, controller.ReadController());
        }

        [TestMethod]
        public void ReadController_WhileLatched_KeepsReturningA()
        {
            var controller = new NESController();
            controller.ButtonPress(Buttons.A);

            controller.SignalController(1);

            Assert.AreEqual(1, controller.ReadController());
            Assert.AreEqual(1, controller.ReadController());
            controller.ButtonRelease(Buttons.A);
            Assert.AreEqual(0, controller.ReadController());
        }

        /// <summary>
        ///     Happens in hosts that pass on every key press, since the keyboard repeats them while a key is held
        /// </summary>
        [TestMethod]
        public void ButtonPress_WhilePressed_StaysPressed()
        {
            var controller = new NESController();
            controller.ButtonPress(Buttons.A);
            controller.ButtonPress(Buttons.A);

            Latch(controller);

            Assert.AreEqual(1, controller.ReadController());
        }

        [TestMethod]
        public void ButtonRelease_OnlyReleasesThatButton()
        {
            var controller = new NESController();
            controller.ButtonPress(Buttons.A);
            controller.ButtonPress(Buttons.B);
            controller.ButtonRelease(Buttons.A);

            Latch(controller);

            Assert.AreEqual(0, controller.ReadController());
            Assert.AreEqual(1, controller.ReadController());
        }

        /// <summary>
        ///     The buttons are stored when the latch is turned off, so a game sees them all at the same moment. The host changes
        ///     them from another thread while a game is reading them.
        /// </summary>
        [TestMethod]
        public void ReadController_ButtonsChangedWhileReading_ReturnsLatchedOnes()
        {
            var controller = new NESController();
            controller.ButtonPress(Buttons.B);

            Latch(controller);
            Assert.AreEqual(0, controller.ReadController(), "A");
            controller.ButtonRelease(Buttons.B);
            controller.ButtonPress(Buttons.Right);

            Assert.AreEqual(1, controller.ReadController(), "B");
            for (var i = 2; i < 8; i++)
                Assert.AreEqual(0, controller.ReadController(), $"Read {i}");
        }

        /// <summary>
        ///     Only bit 0 is connected to the controller
        /// </summary>
        [TestMethod]
        public void SignalController_OnlyUsesBit0()
        {
            var controller = new NESController();
            controller.ButtonPress(Buttons.B);
            Latch(controller);
            controller.ReadController();

            controller.SignalController(0xFE);

            Assert.AreEqual(1, controller.ReadController());
        }

        private static void Latch(NESController controller)
        {
            controller.SignalController(1);
            controller.SignalController(0);
        }
    }
}
