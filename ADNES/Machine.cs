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

            //CPU startup state is always at 4 cycles
            _cpu = new Core(memoryMapper, controller) { Cycles = 4 };
        }

        /// <summary>
        ///     Executes one CPU instruction (or one idle cycle during DMA) and the PPU cycles that elapse alongside it
        /// </summary>
        /// <returns>TRUE if a frame was completed and is ready in the FrameBuffer</returns>
        public bool Step()
        {
            int cpuTicks;

            //If we're not idling (DMA), tick the CPU
            if (_cpuIdleCycles == 0)
            {
                cpuTicks = _cpu.Tick();
            }
            else
            {
                //Otherwise, mark it as an idle cycle and carry on
                _cpuIdleCycles--;
                _cpu.Cycles++;
                cpuTicks = 1;
            }

            //Count how many cycles that instruction took and
            //execute that number of instruction * 3 for the PPU
            //We do ceiling since it's ok for the PPU to overshoot at this point
            for (var i = 0; i < cpuTicks * 3; i++)
            {
                _ppu.Tick();
            }

            //If the PPU has signaled NMI, reset its status and signal the CPU
            if (_ppu.NMI)
            {
                _ppu.NMI = false;
                _cpu.NMI = true;
            }

            //Check to see if there's a frame in the PPU Frame Buffer
            if (!_ppu.FrameReady) return false;

            _ppu.FrameReady = false;
            return true;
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
