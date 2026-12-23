using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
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

        [TestMethod]
        public void Controller1_IsReadByTheROM()
        {
            //Shows color $20 for as long as A is pressed. It waits for vertical blank so the color doesn't change mid-frame.
            var emulator = CreateEmulator(TestRom.BuildProgram(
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
                0xAD, 0x16, 0x40,   //      LDA $4016
                0x29, 0x01,         //      AND #$01
                0x0A, 0x0A, 0x0A, 0x0A, 0x0A, //ASL x 5
                0x8D, 0x07, 0x20,   //      STA $2007
                0xA9, 0x00,         //      LDA #$00
                0x8D, 0x06, 0x20,   //      STA $2006
                0x8D, 0x06, 0x20,   //      STA $2006
                0x4C, 0x00, 0xC0)); //      JMP $C000

            emulator.Start();

            AssertColorIsShown(0x00);
            emulator.Controller1.ButtonPress(Buttons.A);
            AssertColorIsShown(0x20);
            emulator.Controller1.ButtonRelease(Buttons.A);
            AssertColorIsShown(0x00);
            emulator.Stop();
        }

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

        private Emulator CreateEmulator(byte[] rom) => new(rom, frame => frame.CopyTo(_lastFrame, 0), EmulatorSpeed.Turbo);

        /// <summary>
        ///     Builds a ROM that sets the backdrop color, which fills the screen while rendering is disabled
        /// </summary>
        private static byte[] ShowColor(byte color) => TestRom.BuildProgram(
            0xA9, 0x3F,         //$C000 LDA #$3F
            0x8D, 0x06, 0x20,   //      STA $2006
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x06, 0x20,   //      STA $2006
            0xA9, color,        //      LDA #color
            0x8D, 0x07, 0x20,   //      STA $2007
            0xA9, 0x00,         //      LDA #$00
            0x8D, 0x06, 0x20,   //      STA $2006
            0x8D, 0x06, 0x20,   //      STA $2006
            0x4C, 0x19, 0xC0);  //$C019 JMP $C019

        private void AssertColorIsShown(byte color) =>
            Assert.IsTrue(SpinWait.SpinUntil(() => Array.TrueForAll(_lastFrame, pixel => pixel == color), Timeout),
                $"The screen never showed only ${color:X2}, the first pixel is ${_lastFrame[0]:X2}");
    }
}
