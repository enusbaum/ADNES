using System;
using System.Threading;
using System.Threading.Tasks;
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

        /// <summary>
        ///     A browser only has one thread, which its page needs as well. The page would freeze if the Emulator held on to it.
        /// </summary>
        [TestMethod]
        [DataRow(false, DisplayName = "Running")]
        [DataRow(true, DisplayName = "Paused")]
        public void SingleThread_IsSharedWithHost(bool isPaused)
        {
            //Runs one task at a time
            var singleThread = new TaskFactory(new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);
            singleThread.StartNew(_emulator.Start);
            WaitForFrames(1);
            if (isPaused)
                PauseAndWait();

            var hostTask = singleThread.StartNew(() => { });

            Assert.IsTrue(hostTask.Wait(Timeout), "The Emulator didn't let go of the thread");
        }

        [TestMethod]
        public void PauseAndUnpause_WhileStopped_DoNothing()
        {
            _emulator.Pause();
            Assert.AreEqual(EmulatorState.Stopped, _emulator.State);

            _emulator.Unpause();
            Assert.AreEqual(EmulatorState.Stopped, _emulator.State);
        }

        [TestMethod]
        public void TotalCycles_MatchRenderedFrames()
        {
            const int cyclesPerFrame = 341 * 262;

            _emulator.Start();
            WaitForFrames(3);
            _emulator.Stop();
            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout));

            //The last frame was rendered up to one frame ago
            Assert.AreEqual(_emulator.TotalFrames, (double)_emulator.TotalPPUCycles / cyclesPerFrame, 1);

            //The CPU has already counted 4 cycles when the PPU starts
            Assert.AreEqual(_emulator.TotalPPUCycles, (_emulator.TotalCPUCycles - 4) * 3);
        }

        [TestMethod]
        public void TotalCycles_BeforeFirstStart_AreZero()
        {
            Assert.AreEqual(0, _emulator.TotalCPUCycles);
            Assert.AreEqual(0, _emulator.TotalPPUCycles);
        }

        [TestMethod]
        public void TotalFrames_CountsRenderedFrames()
        {
            Assert.AreEqual(0, _emulator.TotalFrames);

            _emulator.Start();
            WaitForFrames(3);
            _emulator.Stop();
            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout));

            Assert.AreEqual(_frames, _emulator.TotalFrames);
        }

        [TestMethod]
        public void TotalFrames_AfterRestart_CountsFromZero()
        {
            var restarted = false;
            var totalAtFirstFrame = -1L;
            _emulator = new Emulator(TestRom.BuildProgram(0x4C, 0x00, 0xC0), _ =>
            {
                if (Volatile.Read(ref restarted) && Interlocked.Read(ref totalAtFirstFrame) == -1)
                    Interlocked.Exchange(ref totalAtFirstFrame, _emulator.TotalFrames);

                Interlocked.Increment(ref _frames);
            }, EmulatorSpeed.Turbo);
            _emulator.Start();
            WaitForFrames(3);
            _emulator.Stop();
            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout));

            Volatile.Write(ref restarted, true);
            _emulator.Start();
            WaitForFrames(1);

            Assert.AreEqual(0, Interlocked.Read(ref totalAtFirstFrame));
        }

        [TestMethod]
        public void TotalFrames_PreviousTaskFinishesFrameAfterRestart_IsNotCounted()
        {
            //Hold up the first frame of both runs, so the first run finishes its frame while the second is on its first
            using var firstRunFrame = new ManualResetEventSlim();
            using var secondRunFrame = new ManualResetEventSlim();
            using var releaseFirstRun = new ManualResetEventSlim();
            using var releaseSecondRun = new ManualResetEventSlim();
            var calls = 0;
            _emulator = new Emulator(TestRom.BuildProgram(0x4C, 0x00, 0xC0), _ =>
            {
                switch (Interlocked.Increment(ref calls))
                {
                    case 1:
                        firstRunFrame.Set();
                        releaseFirstRun.Wait(Timeout);
                        break;
                    case 2:
                        secondRunFrame.Set();
                        releaseSecondRun.Wait(Timeout);
                        break;
                }
            }, EmulatorSpeed.Turbo);
            _emulator.Start();
            var previousTask = _emulator.EmulatorTask;
            Assert.IsTrue(firstRunFrame.Wait(Timeout));
            _emulator.Start();
            Assert.IsTrue(secondRunFrame.Wait(Timeout));

            releaseFirstRun.Set();
            Assert.IsTrue(previousTask.Wait(Timeout), "The previous Emulator Task is still running");
            var totalFrames = _emulator.TotalFrames;
            _emulator.Stop();
            releaseSecondRun.Set();
            Assert.IsTrue(_emulator.EmulatorTask.Wait(Timeout));

            Assert.AreEqual(0, totalFrames);
        }
    }
}
