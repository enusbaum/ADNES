using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using ADNES.Cartridge;
using ADNES.Controller;
using ADNES.Enums;

namespace ADNES
{
    /// <summary>
    ///     The Main Emulator class for ADNES.
    ///
    ///     This class loads the Cartridge and runs the Machine (CPU and PPU) at the desired speed, passing on frames as
    ///     they're completed.
    /// </summary>
    /// <param name="processFrameDelegate"></param>
    /// <param name="emulatorSpeed"></param>
    public class Emulator(
        Emulator.ProcessFrameDelegate processFrameDelegate,
        EmulatorSpeed emulatorSpeed = EmulatorSpeed.Normal)
    {
        /// <summary>
        ///    Delegate used to process a frame of data from the PPU
        /// </summary>
        /// <param name="outputFrame">Raw 8bpp Bitmap data from the NES PPU<param>
        public delegate void ProcessFrameDelegate(byte[] outputFrame);

        //NES System Components
        private Machine _machine;
        private NESCartridge _cartridge;

        /// <summary>
        ///    Task which will contain the Emulator rendering loop while the Emulator is running
        ///
        ///    Completes when the loop ends, or faults if the loop (or the frame delegate) throws
        /// </summary>
        internal Task EmulatorTask { get; private set; }

        /// <summary>
        ///     iNES ROM Data that is loaded into the Emulator
        /// </summary>
        private byte[] _romData;

        /// <summary>
        ///     Player 1 Controller for the Emulator
        /// </summary>
        public readonly IController Controller1 = new NESController();

        /// <summary>
        ///     Flag to determine if the Emulator Task is currently running
        /// </summary>
        public bool IsRunning;

        //Public Statistics

        /// <summary>
        ///     Total CPU Cycles since the Emulator was started
        /// </summary>
        public long TotalCPUCycles => _machine?.CPUCycles ?? 0;

        /// <summary>
        ///     Total PPU Cycles since the Emulator was started
        /// </summary>
        public long TotalPPUCycles => _machine?.PPUCycles ?? 0;

        /// <summary>
        ///     Total Frames Rendered since the Emulator was started
        /// </summary>
        public long TotalFrames => _machine?.RenderedFrames ?? 0;

        /// <summary>
        ///     Height of Frames Rendered by the NES Emulator
        /// </summary>
        public const int Height = 240;

        /// <summary>
        ///     Width of Frames Rendered by the NES Emulator
        /// </summary>
        public const int Width = 256;

        /// <summary>
        ///    Current State of the Emulator
        /// </summary>
        public EmulatorState State => _state;
        private EmulatorState _state;

        /// <summary>
        ///     Event used to pause the Emulator Task
        /// </summary>
        private readonly AutoResetEvent _pauseEvent = new(false);

        /// <summary>
        ///     Used to stop the current Emulator Task, each one gets its own
        /// </summary>
        private CancellationTokenSource _stopSource = new();

        public Emulator(byte[] rom, ProcessFrameDelegate processFrameDelegate, EmulatorSpeed emulatorSpeed = EmulatorSpeed.Normal) : this(processFrameDelegate, emulatorSpeed)
        {
            _romData = rom;
            _cartridge = new NESCartridge(rom);
            _state = EmulatorState.Stopped;
        }

        //Setup Emulator Components

        /// <summary>
        ///     Load new ROM into memory
        /// </summary>
        /// <param name="romData"></param>
        public void LoadRom(byte[] romData)
        {
            //Make sure we're not currently running
            if (IsRunning)
                throw new Exception("Cannot Load ROM while Emulator is Running");

            _romData = romData;
            _cartridge = new NESCartridge(_romData);
        }

        /// <summary>
        ///     News up and Starts the Emulator Task
        ///
        ///     If the Emulator is already running (or hasn't finished stopping), this restarts it from power-on
        /// </summary>
        public void Start()
        {
            //Verify there's a delegate assigned to process frames
            if (processFrameDelegate == null)
                throw new Exception("No Frame Processing Delegate Assigned");

            if (_romData == null)
                throw new Exception("No ROM Data Loaded");

            //Reload the cartridge so we get a new mapper in its power-on state
            _cartridge.LoadROM(_romData);
            var machine = new Machine(_cartridge.MemoryMapper, Controller1);
            _machine = machine;

            //Stop any previous Emulator Task. We don't wait for it to end since that could deadlock if it's inside the
            //frame delegate, which is fine because it only has access to its own Machine.
            _stopSource.Cancel();
            _stopSource = new CancellationTokenSource();
            var stopToken = _stopSource.Token;

            IsRunning = true;
            _state = EmulatorState.Running;
            EmulatorTask = new TaskFactory().StartNew(() => Run(machine, stopToken), TaskCreationOptions.LongRunning).Unwrap();
        }

        /// <summary>
        ///     Signals the Emulator Task to stop
        /// </summary>
        public void Stop()
        {
            IsRunning = false;
            _state = EmulatorState.Stopped;
            _stopSource.Cancel();
        }

        /// <summary>
        ///     Pauses execution of the ADNES
        /// </summary>
        public void Pause()
        {
            //Only pause if we're running
            if (!IsRunning || State != EmulatorState.Running) return;

            _state = EmulatorState.Paused;
        }

        /// <summary>
        ///     Resumes the execution of ADNES from a Paused state
        /// </summary>
        public void Unpause()
        {
            //Only unpause if we're paused
            if (!IsRunning || State != EmulatorState.Paused) return;

            _state = EmulatorState.Running;
            _pauseEvent.Set();
        }

        /// <summary>
        ///     Method used to Run the Emulator Task
        ///
        ///     Task will run until the Emulator is stopped or restarted
        /// </summary>
        /// <param name="machine">The Machine to run, which belongs to this Task alone</param>
        /// <param name="stopToken">Signals this Task to stop</param>
        private async Task Run(Machine machine, CancellationToken stopToken)
        {
            //Frame Timing Stopwatch
            var sw = Stopwatch.StartNew();

            while (IsRunning && !stopToken.IsCancellationRequested)
            {
                //Monitor the PauseEvent to see if we need to pause the emulator
                if (_state == EmulatorState.Paused)
                {
                    WaitHandle.WaitAny([_pauseEvent, stopToken.WaitHandle]);

                    //We may have been stopped while we were paused, so check again before carrying on
                    continue;
                }

                //If this completed a frame, let's render it
                if (machine.Step() && !stopToken.IsCancellationRequested)
                {
                    processFrameDelegate(machine.FrameBuffer);
                    machine.RenderedFrames++;

                    //Throttle our frame rate here to the desired rate (if required)
                    switch (emulatorSpeed)
                    {
                        case EmulatorSpeed.Turbo:
                            continue;
                        case EmulatorSpeed.Normal when sw.ElapsedMilliseconds < 17:
                            await Task.Delay((int)(17 - sw.ElapsedMilliseconds));
                            break;
                        case EmulatorSpeed.Half when sw.ElapsedMilliseconds < 32:
                            await Task.Delay((int)(32 - sw.ElapsedMilliseconds));
                            break;
                    }
                    sw.Restart();
                }
            }
        }
    }
}