using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using ADNES.Controller;
using ADNES.Controller.Enums;
using ADNES.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests
{
    /// <summary>
    ///     Unit Tests for the Emulator the way a host application uses it: a ROM and buttons go in, and frames come out
    /// </summary>
    [TestClass]
    public class Emulator_Tests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        private readonly byte[] _lastFrame = new byte[Emulator.Width * Emulator.Height];

        [TestMethod]
        public void Frame_ShowsWhatTheROMDraws()
        {
            var emulator = CreateEmulator(ShowColor(0x2A));

            emulator.Start();

            AssertColorIsShown(0x2A);
            emulator.Stop();
        }

        /// <summary>
        ///     Bytes only have room for the color itself, so that's what is left of a tinted pixel
        /// </summary>
        [TestMethod]
        [DataRow(0x00)]
        [DataRow(0x20, DisplayName = "Red")]
        [DataRow(0xE0, DisplayName = "Dimmed")]
        public void Frame_InBytes_HasTheColorsWithoutTheirTint(int mask)
        {
            var emulator = CreateEmulator(ShowColor(0x2A, (byte)mask));

            emulator.Start();

            AssertColorIsShown(0x2A);
            emulator.Stop();
        }

        [TestMethod]
        [DataRow(0x00, 0x02A)]
        [DataRow(0x20, 0x06A, DisplayName = "Red")]
        [DataRow(0xE0, 0x1EA, DisplayName = "Dimmed")]
        public void TintedFrame_HasTheTintAsWell(int mask, int expected)
        {
            var lastFrame = new ushort[Emulator.Width * Emulator.Height];
            var emulator = new Emulator(ShowColor(0x2A, (byte)mask), (ushort[] frame) => frame.CopyTo(lastFrame, 0), EmulatorSpeed.Turbo);

            emulator.Start();

            Assert.IsTrue(SpinWait.SpinUntil(() => Array.TrueForAll(lastFrame, pixel => pixel == expected), Timeout));
            emulator.Stop();
        }

        /// <summary>
        ///     Applications from before there was a choice don't say which one they take, and have to keep working
        /// </summary>
        [TestMethod]
        public void Frame_IsInBytesIfTheDelegateTakesEither()
        {
            object frameOfLoadedROM = null;
            object frameOfConstructor = null;
            var emulators = new[]
            {
                new Emulator(frame => frameOfLoadedROM = frame, EmulatorSpeed.Turbo),
                new Emulator(ShowColor(0x2A), frame => frameOfConstructor = frame, EmulatorSpeed.Turbo)
            };

            emulators[0].LoadRom(ShowColor(0x2A));
            foreach (var emulator in emulators)
                emulator.Start();

            Assert.IsTrue(SpinWait.SpinUntil(() => frameOfLoadedROM != null && frameOfConstructor != null, Timeout));
            foreach (var emulator in emulators)
                emulator.Stop();
            Assert.IsInstanceOfType<byte[]>(frameOfLoadedROM);
            Assert.IsInstanceOfType<byte[]>(frameOfConstructor);
        }

        [TestMethod]
        public void Controller1_IsReadByTheROM()
        {
            var emulator = CreateEmulator(ShowWhileAIsPressed(0x16));

            AssertOnlyReads(emulator, emulator.Controller1, emulator.Controller2);
        }

        [TestMethod]
        public void Controller2_IsReadByTheROM()
        {
            var emulator = CreateEmulator(ShowWhileAIsPressed(0x17));

            AssertOnlyReads(emulator, emulator.Controller2, emulator.Controller1);
        }

        /// <summary>
        ///     Presses A on both controllers, of which the ROM reads only one
        /// </summary>
        private void AssertOnlyReads(Emulator emulator, IController controller, IController otherController)
        {
            emulator.Start();

            AssertColorIsShown(0x00);
            controller.ButtonPress(Buttons.A);
            AssertColorIsShown(0x20);
            otherController.ButtonPress(Buttons.A);
            controller.ButtonRelease(Buttons.A);
            AssertColorIsShown(0x00);
            emulator.Stop();
        }

        /// <summary>
        ///     Builds a ROM that shows color $20 for as long as A is pressed. It waits for vertical blank so the color doesn't
        ///     change mid-frame.
        /// </summary>
        /// <param name="register">$16 to read controller 1 at $4016, or $17 to read controller 2 at $4017</param>
        private static byte[] ShowWhileAIsPressed(byte register) => TestRom.BuildProgram(
            0xAD, 0x02, 0x20,   //$C000 LDA $2002
            0x10, 0xFB,         //      BPL $C000
            0xA9, 0x01,         //      LDA #$01
            0x8D, 0x16, 0x40,   //      STA $4016
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x16, 0x40,   //      STA $4016
            0xA9, 0x3F,         //      LDA #$3F
            0x8D, 0x06, 0x20,   //      STA $2006
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x06, 0x20,   //      STA $2006
            0xAD, register, 0x40, //    LDA $4016 or $4017
            0x29, 0x01,         //      AND #$01
            0x0A, 0x0A, 0x0A, 0x0A, 0x0A, //ASL x 5
            0x8D, 0x07, 0x20,   //      STA $2007
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x06, 0x20,   //      STA $2006
            0x8D, 0x06, 0x20,   //      STA $2006
            0x4C, 0x00, 0xC0);  //      JMP $C000

        /// <summary>
        ///     It can always take longer on a busy computer, but never less
        /// </summary>
        [TestMethod]
        [DataRow(EmulatorSpeed.Normal, 60)]
        [DataRow(EmulatorSpeed.Half, 30)]
        public void Speed_LimitsFrameRate(EmulatorSpeed speed, int framesPerSecond)
        {
            const int frames = 12;
            var frameTimes = new List<TimeSpan>();
            var stopwatch = Stopwatch.StartNew();
            var done = new ManualResetEventSlim();
            var emulator = new Emulator(ShowColor(0x2A), _ =>
            {
                frameTimes.Add(stopwatch.Elapsed);
                if (frameTimes.Count == frames)
                    done.Set();
            }, speed);

            emulator.Start();
            Assert.IsTrue(done.Wait(Timeout));
            emulator.Stop();

            //Leave some room, since a frame that's late makes the next ones come sooner to catch up
            var elapsed = frameTimes[frames - 1] - frameTimes[0];
            Assert.IsTrue(elapsed > TimeSpan.FromSeconds((frames - 4.0) / framesPerSecond), $"Took {elapsed}");
        }

        /// <summary>
        ///     Runs an emulator that plays sound and returns the number of samples for each frame. Stops after the given number of
        ///     frames.
        /// </summary>
        private static List<int> CountSamples(EmulatorSpeed speed, int frames)
        {
            var counts = new List<int>();
            var renderedFrames = 0;
            var done = new ManualResetEventSlim();
            var emulator = new Emulator(ShowColor(0x2A), _ =>
            {
                if (++renderedFrames > frames)
                    done.Set();
            }, speed, samples =>
            {
                if (counts.Count < frames)
                    counts.Add(samples.Length);
            });

            emulator.Start();
            Assert.IsTrue(done.Wait(Timeout));
            emulator.Stop();
            Assert.IsTrue(emulator.EmulatorTask.Wait(Timeout));

            return counts;
        }

        /// <summary>
        ///     The first frame is shorter, since the PPU starts in the middle of it
        /// </summary>
        [TestMethod]
        [DataRow(EmulatorSpeed.Normal, 800)]
        [DataRow(EmulatorSpeed.Half, 1600)]
        public void Audio_IsPassedOnWithEveryFrame(EmulatorSpeed speed, int expected)
        {
            var counts = CountSamples(speed, frames: 5);

            Assert.AreEqual(5, counts.Count);
            foreach (var count in counts.Skip(1))
                Assert.AreEqual(expected, count, 1);
        }

        /// <summary>
        ///     There would be far more samples than can be played
        /// </summary>
        [TestMethod]
        public void Audio_InTurbo_IsSilent() => Assert.AreEqual(0, CountSamples(EmulatorSpeed.Turbo, frames: 5).Count);

        [TestMethod]
        public void LoadRom_WhileStopped_ReplacesROM()
        {
            var emulator = CreateEmulator(ShowColor(0x2A));

            emulator.LoadRom(ShowColor(0x16));
            emulator.Start();

            AssertColorIsShown(0x16);
            emulator.Stop();
        }

        [TestMethod]
        public void LoadRom_WhileRunning_Throws()
        {
            var emulator = CreateEmulator(ShowColor(0x2A));
            emulator.Start();

            Assert.ThrowsException<Exception>(() => emulator.LoadRom(ShowColor(0x16)));

            emulator.Stop();
        }

        [TestMethod]
        public void LoadRom_Invalid_ThrowsAndKeepsPreviousROM()
        {
            var emulator = CreateEmulator(ShowColor(0x2A));

            Assert.ThrowsException<Exception>(() => emulator.LoadRom(new byte[16]));

            emulator.Start();
            AssertColorIsShown(0x2A);
            emulator.Stop();
        }

        [TestMethod]
        public void Constructor_InvalidROM_Throws() =>
            Assert.ThrowsException<Exception>(() => new Emulator(new byte[16], _ => { }));

        [TestMethod]
        public void Start_WithoutROM_Throws() =>
            Assert.ThrowsException<Exception>(() => new Emulator(_ => { }).Start());

        [TestMethod]
        public void Start_WithoutDelegate_Throws() =>
            Assert.ThrowsException<Exception>(() => new Emulator(ShowColor(0x2A), null).Start());

        [TestMethod]
        public void Start_WithoutTintedDelegate_Throws() =>
            Assert.ThrowsException<Exception>(() => new Emulator(ShowColor(0x2A), processTintedFrameDelegate: null).Start());

        private Emulator CreateEmulator(byte[] rom) => new(rom, frame => frame.CopyTo(_lastFrame, 0), EmulatorSpeed.Turbo);

        /// <summary>
        ///     Builds a ROM that sets the backdrop color, which fills the screen while rendering is disabled
        /// </summary>
        /// <param name="color"></param>
        /// <param name="mask">PPUMASK, of which bits 5-7 tint the screen</param>
        private static byte[] ShowColor(byte color, byte mask = 0) => TestRom.BuildProgram(
            0xA9, 0x3F,         //$C000 LDA #$3F
            0x8D, 0x06, 0x20,   //      STA $2006
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x06, 0x20,   //      STA $2006
            0xA9, color,        //      LDA #color
            0x8D, 0x07, 0x20,   //      STA $2007
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x06, 0x20,   //      STA $2006
            0x8D, 0x06, 0x20,   //      STA $2006
            0xA9, mask,         //      LDA #mask
            0x8D, 0x01, 0x20,   //      STA $2001
            0x4C, 0x1E, 0xC0);  //$C01E JMP $C01E

        private void AssertColorIsShown(byte color) =>
            Assert.IsTrue(SpinWait.SpinUntil(() => Array.TrueForAll(_lastFrame, pixel => pixel == color), Timeout),
                $"The screen never showed only ${color:X2}, the first pixel is ${_lastFrame[0]:X2}");
    }
}
