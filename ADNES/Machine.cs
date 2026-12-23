using ADNES.APU.Output;
using ADNES.Cartridge.Mappers;
using ADNES.Controller;
using ADNES.CPU;

namespace ADNES
{
    /// <summary>
    ///     The NES itself: the CPU, APU and PPU wired up to a cartridge and controllers, and the timing between them
    ///
    ///     An instance represents the console from the moment it's powered on. To reset it, create a new one with a
    ///     newly loaded cartridge, since the PPU registers itself with the cartridge's mapper and can only do so once.
    /// </summary>
    internal class Machine
    {
        private readonly Core _cpu;
        private readonly APU.Core _apu;
        private readonly PPU.Core _ppu;
        private readonly IMapper _memoryMapper;

        /// <summary>
        ///     CPU cycles left to idle while an OAM DMA is in progress
        /// </summary>
        private int _cpuIdleCycles;

        /// <summary>
        ///     CPU startup state is always at 4 cycles
        /// </summary>
        private const int StartupCycles = 4;

        /// <summary>
        ///     CPU cycle that the APU and PPU have caught up to
        /// </summary>
        private long _caughtUpCycle = StartupCycles;

        /// <summary>
        ///     Number of PPU cycles already executed of the CPU cycle that's in progress
        /// </summary>
        private int _ppuCyclesIntoCPUCycle;

        /// <summary>
        ///     Set once the APU and PPU have caught up to the last cycle of the CPU instruction that's in progress
        /// </summary>
        private bool _isLastCycle;

        /// <summary>
        ///     NMI signal of the PPU at the end of the previous CPU cycle, since the CPU only reacts to it turning on
        /// </summary>
        private bool _previousNMISignal;

        /// <summary>
        ///     Set when the NMI signal has turned on, but the CPU hasn't checked for it yet
        /// </summary>
        private bool _nmiDetected;

        /// <summary>
        ///     Total CPU Cycles since power-on
        /// </summary>
        public long CPUCycles => _cpu.Cycles;

        /// <summary>
        ///     Total PPU Cycles since power-on
        /// </summary>
        public long PPUCycles => _ppu.Cycles;

        /// <summary>
        ///     Total Frames handed to the host since power-on, counted by the Emulator Task running this Machine
        /// </summary>
        public long RenderedFrames { get; set; }

        /// <summary>
        ///     Raw 8bpp Bitmap data of the frame being rendered by the PPU
        /// </summary>
        public byte[] FrameBuffer => _ppu.FrameBuffer;

        /// <summary>
        ///     News up the NES components in their power-on state
        /// </summary>
        /// <param name="memoryMapper">Cartridge Memory Mapper</param>
        /// <param name="controller1">NES Controller (Player 1)</param>
        /// <param name="controller2">NES Controller (Player 2)</param>
        /// <param name="audioOutput">Where the sound goes, or null if nobody is listening</param>
        public Machine(
            IMapper memoryMapper, IController controller1, IController controller2, AudioOutput audioOutput = null)
        {
            _memoryMapper = memoryMapper;
            _ppu = new PPU.Core(memoryMapper, DMATransfer);
            _apu = new APU.Core(audioOutput);
            _cpu = new Core(memoryMapper, controller1, controller2, _apu) { Cycles = StartupCycles };
            _cpu.CPUMemory.Synchronize = Synchronize;
        }

        /// <summary>
        ///     Executes one CPU instruction (or one idle cycle during DMA) and the APU and PPU cycles that elapse alongside it
        /// </summary>
        /// <returns>TRUE if a frame was completed and is ready in the FrameBuffer</returns>
        public bool Step()
        {
            //If we're not idling (DMA), tick the CPU
            if (_cpuIdleCycles == 0)
            {
                _cpu.Tick();

                //Most instructions don't access the APU or PPU, so those still have to catch up
                if (!_isLastCycle)
                    CatchUpToLastCycle(_cpu.Cycles - 1);

                _isLastCycle = false;
            }
            else
            {
                //Otherwise, mark it as an idle cycle and carry on
                _cpuIdleCycles--;
                _cpu.Cycles++;
            }

            CatchUp(_cpu.Cycles);

            //Check to see if there's a frame in the PPU Frame Buffer
            if (!_ppu.FrameReady) return false;

            _ppu.FrameReady = false;
            return true;
        }

        /// <summary>
        ///     Lets the APU and PPU catch up with the CPU in the middle of an instruction, right before it accesses them
        ///
        ///     Instructions do so in their last cycle. We ignore the exceptions, which are those that read, modify and
        ///     then write a value (such as INC) and do so over their last three cycles.
        /// </summary>
        private void Synchronize()
        {
            if (_isLastCycle) return;

            //By now the CPU has counted any extra cycles, but not yet the base cycles of the instruction
            CatchUpToLastCycle(_cpu.Cycles + _cpu.Instruction.Cycles - 1);

            //The access itself is after 2 of the 3 PPU cycles, which leaves one before the CPU looks at the NMI signal
            _apu.Tick();
            _ppu.Tick();
            _ppu.Tick();
            _ppuCyclesIntoCPUCycle = 2;
        }

        /// <summary>
        ///     Runs the APU and PPU until the last cycle of the current CPU instruction, which is when the CPU checks for interrupts
        ///
        ///     An interrupt that's signaled during the last cycle has to wait until after the next instruction
        ///
        ///     https://wiki.nesdev.com/w/index.php/CPU_interrupts#Detailed_interrupt_behavior
        /// </summary>
        /// <param name="lastCycle">CPU cycle that the last cycle of the instruction starts at</param>
        private void CatchUpToLastCycle(long lastCycle)
        {
            CatchUp(lastCycle, isWriteNext: _cpu.CPUMemory.IsWriting);
            _isLastCycle = true;

            _cpu.IRQ = _apu.IRQ || _memoryMapper.IRQ;

            if (!_nmiDetected) return;

            _nmiDetected = false;
            _cpu.NMI = true;
        }

        /// <summary>
        ///     Runs the APU and PPU until they have caught up to the given CPU cycle
        /// </summary>
        /// <param name="cpuCycle"></param>
        /// <param name="isWriteNext">Whether the CPU writes something in that cycle, so it can't be halted right before</param>
        private void CatchUp(long cpuCycle, bool isWriteNext = false)
        {
            while (_caughtUpCycle < cpuCycle)
            {
                RunCycle();

                var canHaltCPU = !isWriteNext || _caughtUpCycle < cpuCycle;

                //The CPU reaches the given cycle that much later
                if (_apu.DMC.NeedsByte && canHaltCPU)
                    cpuCycle += ReadSampleByte();
            }
        }

        /// <summary>
        ///     Runs the APU and PPU for the rest of the current CPU cycle, which is 1 APU and 3 PPU cycles
        /// </summary>
        private void RunCycle()
        {
            if (_ppuCyclesIntoCPUCycle == 0)
                _apu.Tick();

            for (; _ppuCyclesIntoCPUCycle < 3; _ppuCyclesIntoCPUCycle++)
                _ppu.Tick();

            _ppuCyclesIntoCPUCycle = 0;
            _caughtUpCycle++;

            var nmiSignal = _ppu.NMI;
            if (nmiSignal && !_previousNMISignal)
                _nmiDetected = true;

            _previousNMISignal = nmiSignal;
        }

        /// <summary>
        ///     Reads the next byte of the sample that the DMC is playing, for which the CPU is halted
        ///
        ///     An OAM DMA that's in progress goes on until the byte is read
        ///
        ///     https://www.nesdev.org/wiki/DMA#DMC_DMA
        /// </summary>
        /// <returns>Number of cycles that the CPU was halted for</returns>
        private long ReadSampleByte()
        {
            var start = _cpu.Cycles;

            //It takes one cycle to halt the CPU, one in which nothing happens, and maybe one more until memory can be read
            RunHaltedCycle();
            RunHaltedCycle();
            if (!_apu.CanReadMemoryNext)
                RunHaltedCycle();

            _cpu.Cycles++;
            RunCycle();
            _apu.DMC.Load(_memoryMapper.ReadByte(_apu.DMC.Address));

            //The OAM DMA now also has to wait until it can read memory again
            if (_cpuIdleCycles > 0)
                _cpuIdleCycles++;

            return _cpu.Cycles - start;
        }

        /// <summary>
        ///     Runs one CPU cycle while the CPU is halted, but the memory is free for an OAM DMA
        /// </summary>
        private void RunHaltedCycle()
        {
            if (_cpuIdleCycles > 0)
                _cpuIdleCycles--;

            _cpu.Cycles++;
            RunCycle();
        }

        /// <summary>
        ///     Delegate used to transfer information between CPU memory (typically CPU RAM) and the PPU OAM buffer
        ///
        ///     https://wiki.nesdev.com/w/index.php/PPU_registers#OAMDMA
        /// </summary>
        /// <param name="oam">OAM Memory -- always 256 bytes</param>
        /// <param name="oamOffset"></param>
        /// <param name="offset"></param>
        /// <returns></returns>
        private byte[] DMATransfer(byte[] oam, int oamOffset, int offset)
        {
            for (var i = 0; i < 256; i++)
            {
                oam[(oamOffset + i) % 256] = _cpu.CPUMemory.ReadByte(offset + i);
            }

            /*
             *DMA Transfer consumes 513 cycles of the CPU, so we mark those cycles
             *as idle cycles, which basically means we'll keep ticking the PPU 3 times
             *for each idle CPU cycle, and the CPU will tick once the idle cycles are
             *passed
             *
             *The first of them halts the CPU. If that's one of the cycles that memory can be
             *read in, which is every other, it takes an extra cycle until the next one
             *Not even joking: https://wiki.nesdev.com/w/index.php/PPU_registers#OAMDMA
             */
            _cpuIdleCycles = 513;
            if (_apu.CanReadMemoryNext) _cpuIdleCycles++;

            return oam;
        }
    }
}
