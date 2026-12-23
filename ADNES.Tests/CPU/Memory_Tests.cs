using System.Collections.Generic;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.Controller;
using ADNES.Controller.Enums;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the CPU memory map
    ///     https://www.nesdev.org/wiki/CPU_memory_map
    /// </summary>
    [TestClass]
    public class Memory_Tests
    {
        private readonly RecordingMapper _mapper = new();
        private readonly NESController _controller1 = new();
        private readonly NESController _controller2 = new();
        private readonly ADNES.APU.Core _apu = new();
        private readonly Memory _memory;

        public Memory_Tests()
        {
            _memory = new Memory(_mapper, _controller1, _controller2, _apu)
            {
                Synchronize = () => _mapper.Log.Add("Synchronize")
            };
        }

        /// <summary>
        ///     There are only 2KB of RAM, which repeat 4 times
        /// </summary>
        [TestMethod]
        [DataRow(0x0000, 0x0800)]
        [DataRow(0x07FF, 0x1FFF)]
        [DataRow(0x1234, 0x0234)]
        public void RAM_RepeatsEvery2KB(int writeAddress, int readAddress)
        {
            _memory.WriteByte(writeAddress, 0x99);

            Assert.AreEqual(0x99, _memory.ReadByte(readAddress));
            Assert.AreEqual(0, _memory.ReadByte(readAddress ^ 1));
            Assert.AreEqual(0, _mapper.Log.Count);
        }

        [TestMethod]
        [DataRow(0x2000, 0x2000)]
        [DataRow(0x2007, 0x2007)]
        [DataRow(0x2008, 0x2000)]
        [DataRow(0x3456, 0x2006)]
        [DataRow(0x3FFF, 0x2007)]
        public void PPURegisters_RepeatEvery8Bytes(int address, int register)
        {
            _memory.ReadByte(address);
            _memory.WriteByte(address, 0x99);

            CollectionAssert.AreEqual(
                new[] { "Synchronize", $"Read {register:X4}", "Synchronize", $"Write {register:X4} 99" }, _mapper.Log);
        }

        /// <summary>
        ///     Reads of ROM or RAM don't affect the PPU, but writes can switch the bank it's drawing from
        /// </summary>
        [TestMethod]
        [DataRow(0x6000)]
        [DataRow(0x8000)]
        [DataRow(0xFFFF)]
        public void Cartridge_IsConnected(int address)
        {
            Assert.AreEqual(RecordingMapper.ReadValue, _memory.ReadByte(address));
            _memory.WriteByte(address, 0x99);

            CollectionAssert.AreEqual(new[] { $"Read {address:X4}", "Synchronize", $"Write {address:X4} 99" }, _mapper.Log);
        }

        /// <summary>
        ///     The MMC5 has registers here that tell where the PPU is, so it has to catch up before each read as well
        /// </summary>
        [TestMethod]
        [DataRow(0x4020)]
        [DataRow(0x5204)]
        [DataRow(0x5FFF)]
        public void CartridgeRegisters_SynchronizeBeforeReading(int address)
        {
            Assert.AreEqual(RecordingMapper.ReadValue, _memory.ReadByte(address));

            CollectionAssert.AreEqual(new[] { "Synchronize", $"Read {address:X4}" }, _mapper.Log);
        }

        /// <summary>
        ///     The APU can't use the memory during a write, so this has to be known by the time that it catches up
        /// </summary>
        [TestMethod]
        public void IsWriting_IsKnownWhenSynchronizing()
        {
            var isWriting = new List<bool>();
            _memory.Synchronize = () => isWriting.Add(_memory.IsWriting);

            _memory.WriteByte(0x2000, 0x00);
            _memory.ReadByte(0x2002);
            _memory.WriteByte(0x4015, 0x00);
            _memory.ReadByte(0x4015);
            _memory.WriteByte(0x8000, 0x00);

            CollectionAssert.AreEqual(new[] { true, false, true, false, true }, isWriting);
        }

        [TestMethod]
        public void IsWriting_IncludesRAM()
        {
            _memory.WriteByte(0x0200, 0x00);
            Assert.IsTrue(_memory.IsWriting);

            _memory.ReadByte(0x0200);
            Assert.IsFalse(_memory.IsWriting);
        }

        [TestMethod]
        public void OAMDMA_WriteReachesThePPU()
        {
            _memory.WriteByte(0x4014, 0x02);

            CollectionAssert.AreEqual(new[] { "Synchronize", "Write 4014 02" }, _mapper.Log);
        }

        /// <summary>
        ///     The APU and the rest of this range are inside the CPU, so the cartridge isn't involved
        /// </summary>
        [TestMethod]
        [DataRow(0x4000)]
        [DataRow(0x4013)]
        [DataRow(0x4015)]
        [DataRow(0x4016)]
        [DataRow(0x4017)]
        [DataRow(0x4018)]
        [DataRow(0x401F)]
        public void InternalRegisters_DoNotReachTheCartridge(int address)
        {
            _memory.ReadByte(address);
            _memory.WriteByte(address, 0x99);

            CollectionAssert.DoesNotContain(_mapper.Log, $"Read {address:X4}");
            CollectionAssert.DoesNotContain(_mapper.Log, $"Write {address:X4} 99");
        }

        /// <summary>
        ///     The APU has to catch up with the CPU before each access
        /// </summary>
        [TestMethod]
        public void APURegisters_ReachTheAPU()
        {
            _memory.WriteByte(0x4015, 0x02);
            _memory.WriteByte(0x4007, 0x00);

            Assert.AreEqual(0x02, _memory.ReadByte(0x4015));
            CollectionAssert.AreEqual(new[] { "Synchronize", "Synchronize", "Synchronize" }, _mapper.Log);
        }

        /// <summary>
        ///     Reads of $4017 belong to the second controller, but writes to the APU
        /// </summary>
        [TestMethod]
        public void FrameCounter_WritesReachTheAPU()
        {
            _memory.WriteByte(0x4017, 0x40);

            for (var i = 0; i < 100_000; i++)
                _apu.Tick();

            Assert.IsFalse(_apu.IRQ);
        }

        [TestMethod]
        [DataRow(0x10000, 0x0000)]
        [DataRow(0x10123, 0x0123)]
        public void Address_WrapsAt16Bits(int address, int expectedAddress)
        {
            _memory.WriteByte(address, 0x99);

            Assert.AreEqual(0x99, _memory.ReadByte(expectedAddress));
            Assert.AreEqual(0x99, _memory.ReadByte(address));
        }

        /// <summary>
        ///     Controllers only connect to the lowest bits. The others keep what was last on the data bus, which is the upper half
        ///     of the address. Some games, such as Paperboy, only recognize a button if the whole byte is $41.
        ///
        ///     https://www.nesdev.org/wiki/Controller_reading#Unconnected_data_lines_and_open_bus
        /// </summary>
        [TestMethod]
        [DataRow(0x4016)]
        [DataRow(0x4017)]
        public void Controller_UnconnectedBitsAreOpenBus(int address)
        {
            _controller1.ButtonPress(Buttons.B);
            _controller2.ButtonPress(Buttons.B);
            LatchControllers();

            Assert.AreEqual(0x40, _memory.ReadByte(address), "A");
            Assert.AreEqual(0x41, _memory.ReadByte(address), "B");
            Assert.AreEqual(0x40, _memory.ReadByte(address), "Select");
        }

        /// <summary>
        ///     A single write tells both controllers to store their buttons, but each has its own address to read them from. Games
        ///     usually read them in turns.
        /// </summary>
        [TestMethod]
        public void Controllers_AreLatchedTogetherAndReadSeparately()
        {
            _controller1.ButtonPress(Buttons.A | Buttons.Start | Buttons.Right);
            _controller2.ButtonPress(Buttons.B | Buttons.Start | Buttons.Left);
            LatchControllers();

            var buttons1 = 0;
            var buttons2 = 0;
            for (var i = 0; i < 8; i++)
            {
                buttons1 |= (_memory.ReadByte(0x4016) & 1) << i;
                buttons2 |= (_memory.ReadByte(0x4017) & 1) << i;
            }

            Assert.AreEqual(Buttons.A | Buttons.Start | Buttons.Right, (Buttons)buttons1);
            Assert.AreEqual(Buttons.B | Buttons.Start | Buttons.Left, (Buttons)buttons2);
        }

        /// <summary>
        ///     Writes to the address of the second controller belong to the APU, so they don't start its sequence over
        /// </summary>
        [TestMethod]
        public void Controller2_IsNotLatchedByItsOwnAddress()
        {
            _controller2.ButtonPress(Buttons.B);
            LatchControllers();
            _memory.ReadByte(0x4017);

            _memory.WriteByte(0x4017, 1);
            _memory.WriteByte(0x4017, 0);

            Assert.AreEqual(0x41, _memory.ReadByte(0x4017), "B");
        }

        private void LatchControllers()
        {
            _memory.WriteByte(0x4016, 1);
            _memory.WriteByte(0x4016, 0);
        }

        [TestMethod]
        [DataRow(0x4000, DisplayName = "Write-only APU register")]
        [DataRow(0x4014, DisplayName = "OAM DMA")]
        [DataRow(0x401F, DisplayName = "Disabled test register")]
        public void NothingConnected_ReadsAsOpenBus(int address) => Assert.AreEqual(0x40, _memory.ReadByte(address));

        /// <summary>
        ///     Keeps track of what reaches the cartridge
        /// </summary>
        private class RecordingMapper() : MapperBase(new byte[0x8000], null, NametableMirroring.Horizontal)
        {
            public const byte ReadValue = 0x5A;

            public List<string> Log { get; } = [];

            public override byte ReadByte(int offset)
            {
                Log.Add($"Read {offset:X4}");
                return ReadValue;
            }

            public override void WriteByte(int offset, byte data) => Log.Add($"Write {offset:X4} {data:X2}");
        }
    }
}
