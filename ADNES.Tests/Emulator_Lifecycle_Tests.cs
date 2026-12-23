using System;
using System.Threading;
using ADNES.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests
{
    /// <summary>
    ///     Unit Tests for starting, pausing and stopping the Emulator Task
    /// </summary>
    [TestClass]
    public class Emulator_Lifecycle_Tests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

        private Emulator _emulator;
        private int _frames;

        [TestInitialize]
        public void Initialize()
        {
            //JMP $C000
            _frames = 0;
            _emulator = new Emulator(TestRom.BuildProgram(0x4C, 0x00, 0xC0), _ => Interlocked.Increment(ref _frames), EmulatorSpeed.Turbo);
        }

        [TestCleanup]
        public void Cleanup() => _emulator.Stop();

        private void WaitForFrames(int count)
        {
            var target = Volatile.Read(ref _frames) + count;
            Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref _frames) >= target, Timeout), "No frames were rendered");
        }

        /// <summary>
        ///     Pauses and waits for the Emulator Task to actually come to a halt
        /// </summary>
        private void PauseAndWait()
        {
            _emulator.Pause();
            int before;
            do
            {
                before = Volatile.Read(ref _frames);
                Thread.Sleep(50);
            } while (Volatile.Read(ref _frames) != before);
        }

        [TestMethod]
        public void Start_RendersFrames()
        {
            _emulator.Start();

            WaitForFrames(2);

            Assert.IsTrue(_emulator.IsRunning);
            Assert.AreEqual(EmulatorState.Running, _emulator.State);
        }

        [TestMethod]
        public void Stop_WhileRunning_EndsTaskAndSetsState()
        {
            _emulator.Start();
            WaitForFrames(1);

            _emulator.Stop();

            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout), "The Emulator Task is still running");
            Assert.IsFalse(_emulator.IsRunning);
            Assert.AreEqual(EmulatorState.Stopped, _emulator.State);
        }

        [TestMethod]
        public void Stop_WhilePaused_EndsTaskAndSetsState()
        {
            _emulator.Start();
            WaitForFrames(1);
            PauseAndWait();

            _emulator.Stop();

            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout), "The Emulator Task is still running");
            Assert.IsFalse(_emulator.IsRunning);
            Assert.AreEqual(EmulatorState.Stopped, _emulator.State);
        }

        [TestMethod]
        public void Start_WhileRunning_RestartsWithOneTask()
        {
            _emulator.Start();
            WaitForFrames(1);
            var previousTask = _emulator.EmulatorTask;

            _emulator.Start();

            Assert.IsTrue(previousTask.Wait(Timeout), "The previous Emulator Task is still running");
            WaitForFrames(2);
            Assert.IsTrue(_emulator.IsRunning);
        }

        [TestMethod]
        public void Start_WhilePaused_RestartsWithOneTask()
        {
            _emulator.Start();
            WaitForFrames(1);
            PauseAndWait();
            var previousTask = _emulator.EmulatorTask;

            _emulator.Start();

            Assert.IsTrue(previousTask.Wait(Timeout), "The previous Emulator Task is still running");
            WaitForFrames(2);
            Assert.AreEqual(EmulatorState.Running, _emulator.State);
        }

        [TestMethod]
        public void Start_BeforePreviousTaskHasStopped_RestartsWithOneTask()
        {
            //Hold up the first frame, so the task can't end until after it's been restarted
            using var firstFrame = new ManualResetEventSlim();
            using var releaseFirstFrame = new ManualResetEventSlim();
            var calls = 0;
            _emulator = new Emulator(TestRom.BuildProgram(0x4C, 0x00, 0xC0), _ =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    firstFrame.Set();
                    releaseFirstFrame.Wait(Timeout);
                }

                Interlocked.Increment(ref _frames);
            }, EmulatorSpeed.Turbo);

            _emulator.Start();
            var previousTask = _emulator.EmulatorTask;
            Assert.IsTrue(firstFrame.Wait(Timeout));

            _emulator.Stop();
            _emulator.Start();
            releaseFirstFrame.Set();

            Assert.IsTrue(previousTask.Wait(Timeout), "The previous Emulator Task is still running");
            WaitForFrames(2);
            Assert.IsTrue(_emulator.IsRunning);
        }

        [TestMethod]
        public void Unpause_ResumesRenderingFrames()
        {
            _emulator.Start();
            WaitForFrames(1);
            PauseAndWait();
            Assert.AreEqual(EmulatorState.Paused, _emulator.State);

            _emulator.Unpause();

            WaitForFrames(2);
            Assert.AreEqual(EmulatorState.Running, _emulator.State);
        }

        [TestMethod]
        public void Pause_AfterStopAndRestart_StillPauses()
        {
            //Stopping must not leave a signal behind that cancels out the next pause
            _emulator.Start();
            WaitForFrames(1);
            _emulator.Stop();
            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout));

            _emulator.Start();
            WaitForFrames(1);
            PauseAndWait();
            var frames = _frames;
            Thread.Sleep(50);

            Assert.AreEqual(EmulatorState.Paused, _emulator.State);
            Assert.AreEqual(frames, _frames);
        }

        [TestMethod]
        public void TotalCycles_BeforeFirstStart_AreZero()
        {
            Assert.AreEqual(0, _emulator.TotalCPUCycles);
            Assert.AreEqual(0, _emulator.TotalPPUCycles);
        }
    }
}