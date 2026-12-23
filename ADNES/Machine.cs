using ADNES.Cartridge.Mappers;
using ADNES.Controller;
using ADNES.CPU;

namespace ADNES
{
    /// <summary>
    ///     The NES itself: the CPU and PPU wired up to a cartridge and controller, and the timing between them
    ///
    ///     An instance represents the console from the moment it's powered on. To reset it, create a new one with a
    ///     newly loaded cartridge, since the PPU registers itself with the cartridge's mapper and can only do so once.
    /// </summary>
    internal class Machine
    {
        private readonly Core _cpu;
        private readonly PPU.Core _ppu;

        /// <summary>
        ///     CPU cycles left to idle while an OAM DMA is in progress
        /// </summary>
        private int _cpuIdleCycles;

        /// <summary>
        ///     CPU startup state is always at 4 cycles
        /// </summary>
        private const int StartupCycles = 4;

        /// <summary>
        ///     CPU cycle that the PPU has caught up to
        /// </summary>
        private long _ppuCPUCycle = StartupCycles;

        /// <summary>
        ///     Number of PPU cycles already executed of the CPU cycle that's in progress
        /// </summary>
        private int _ppuCyclesIntoCPUCycle;

        /// <summary>
        ///     Set once the PPU has caught up to the last cycle of the CPU instruction that's in progress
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
        /// <param name="controller">NES Controller (Player 1)</param>
        public Machine(IMapper memoryMapper, IController controller)
        {
            _ppu = new PPU.Core(memoryMapper, DMATransfer);

            _cpu = new Core(memoryMapper, controller) { Cycles = StartupCycles };
            _cpu.CPUMemory.SynchronizePPU = SynchronizePPU;
        }

        /// <summary>
        ///     Executes one CPU instruction (or one idle cycle during DMA) and the PPU cycles that elapse alongside it
        /// </summary>
        /// <returns>TRUE if a frame was completed and is ready in the FrameBuffer</returns>
        public bool Step()
        {
            //If we're not idling (DMA), tick the CPU
            if (_cpuIdleCycles == 0)
            {
                _cpu.Tick();

                //Most instructions don't access the PPU, so it still has to catch up
                if (!_isLastCycle)
                    RunPPUToLastCycle(_cpu.Cycles - 1);

                _isLastCycle = false;
            }
            else
            {
                //Otherwise, mark it as an idle cycle and carry on
                _cpuIdleCycles--;
                _cpu.Cycles++;
            }

            RunPPU(_cpu.Cycles);

            //Check to see if there's a frame in the PPU Frame Buffer
            if (!_ppu.FrameReady) return false;

            _ppu.FrameReady = false;
            return true;
        }

        /// <summary>
        ///     Lets the PPU catch up with the CPU in the middle of an instruction, right before it accesses the PPU
        ///
        ///     Instructions do so in their last cycle. We ignore the exceptions, which are those that read, modify and
        ///     then write a value (such as INC) and do so over their last three cycles.
        /// </summary>
        private void SynchronizePPU()
        {
            if (_isLastCycle) return;

            //By now the CPU has counted any extra cycles, but not yet the base cycles of the instruction
            RunPPUToLastCycle(_cpu.Cycles + _cpu.Instruction.Cycles - 1);

            //The access itself is after 2 of the 3 PPU cycles, which leaves one before the CPU looks at the NMI signal
            _ppu.Tick();
            _ppu.Tick();
            _ppuCyclesIntoCPUCycle = 2;
        }

        /// <summary>
        ///     Runs the PPU until the last cycle of the current CPU instruction, which is when the CPU checks for an NMI
        ///
        ///     An NMI that's signaled during the last cycle has to wait until after the next instruction
        ///
        ///     https://wiki.nesdev.com/w/index.php/CPU_interrupts#Detailed_interrupt_behavior
        /// </summary>
        /// <param name="lastCycle">CPU cycle that the last cycle of the instruction starts at</param>
        private void RunPPUToLastCycle(long lastCycle)
        {
            RunPPU(lastCycle);
            _isLastCycle = true;

            if (!_nmiDetected) return;

            _nmiDetected = false;
            _cpu.NMI = true;
        }

        /// <summary>
        ///     Runs the PPU until it has caught up to the given CPU cycle, at 3 PPU cycles for each
        /// </summary>
        /// <param name="cpuCycle"></param>
        private void RunPPU(long cpuCycle)
        {
            while (_ppuCPUCycle < cpuCycle)
            {
                for (; _ppuCyclesIntoCPUCycle < 3; _ppuCyclesIntoCPUCycle++)
                    _ppu.Tick();

                _ppuCyclesIntoCPUCycle = 0;
                _ppuCPUCycle++;

                var nmiSignal = _ppu.NMI;
                if (nmiSignal && !_previousNMISignal)
                    _nmiDetected = true;

                _previousNMISignal = nmiSignal;
            }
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
             *If DMA occurs on an odd CPU cycle, it takes an extra cycle
             *Not even joking: https://wiki.nesdev.com/w/index.php/PPU_registers#OAMDMA
             */
            _cpuIdleCycles = 513;
            if (_cpu.Cycles % 2 == 1) _cpuIdleCycles++;

            return oam;
        }
    }
}
