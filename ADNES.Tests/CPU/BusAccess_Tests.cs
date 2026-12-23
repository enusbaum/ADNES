using System.Collections.Generic;
using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the reads and writes that instructions do as a side effect. They don't use the value, but registers
    ///     react to being accessed.
    ///
    ///     https://www.nesdev.org/wiki/CPU_addressing_modes
    /// </summary>
    [TestClass]
    public class BusAccess_Tests
    {
        /// <summary>
        ///     The CPU adds the index to the lower byte of the address first. If that crosses a page, it reads from the wrong one
        ///     while it corrects the upper byte.
        /// </summary>
        [TestMethod]
        [DataRow((byte)0xBD, 0x50F0, 0x05, new[] { "Read 50F5" }, DisplayName = "LDA $50F0,X")]
        [DataRow((byte)0xBD, 0x50F0, 0x20, new[] { "Read 5010", "Read 5110" }, DisplayName = "LDA $50F0,X crossing a page")]
        [DataRow((byte)0xB9, 0x50F0, 0x20, new[] { "Read 5010", "Read 5110" }, DisplayName = "LDA $50F0,Y crossing a page")]
        [DataRow((byte)0xBE, 0x50F0, 0x20, new[] { "Read 5010", "Read 5110" }, DisplayName = "LDX $50F0,Y crossing a page")]
        [DataRow((byte)0x1C, 0x50F0, 0x05, new[] { "Read 50F5" }, DisplayName = "NOP $50F0,X")]
        [DataRow((byte)0x1C, 0x50F0, 0x20, new[] { "Read 5010", "Read 5110" }, DisplayName = "NOP $50F0,X crossing a page")]
        [DataRow((byte)0x0C, 0x50F0, 0x00, new[] { "Read 50F0" }, DisplayName = "NOP $50F0")]
        public void Read_CrossingPage_ReadsTwice(byte opcode, int address, int index, string[] expected) =>
            AssertAccesses(opcode, address, index, expected);

        /// <summary>
        ///     Writing to the wrong page would do damage, so instructions that write always read first
        /// </summary>
        [TestMethod]
        [DataRow((byte)0x8D, 0x5000, 0x00, new[] { "Write 5000 42" }, DisplayName = "STA $5000")]
        [DataRow((byte)0x9D, 0x5000, 0x05, new[] { "Read 5005", "Write 5005 42" }, DisplayName = "STA $5000,X")]
        [DataRow((byte)0x9D, 0x50F0, 0x20, new[] { "Read 5010", "Write 5110 42" }, DisplayName = "STA $50F0,X crossing a page")]
        [DataRow((byte)0x99, 0x5000, 0x05, new[] { "Read 5005", "Write 5005 42" }, DisplayName = "STA $5000,Y")]
        [DataRow((byte)0x9E, 0x5000, 0x05, new[] { "Read 5005", "Write 5005 01" }, DisplayName = "SHX $5000,Y")]
        public void Write_Indexed_ReadsFirst(byte opcode, int address, int index, string[] expected) =>
            AssertAccesses(opcode, address, index, expected);

        [TestMethod]
        [DataRow((byte)0xB1, 0x50F0, 0x05, new[] { "Read 50F5" }, DisplayName = "LDA ($10),Y")]
        [DataRow((byte)0xB1, 0x50F0, 0x20, new[] { "Read 5010", "Read 5110" }, DisplayName = "LDA ($10),Y crossing a page")]
        [DataRow((byte)0x91, 0x50F0, 0x05, new[] { "Read 50F5", "Write 50F5 42" }, DisplayName = "STA ($10),Y")]
        [DataRow((byte)0x91, 0x50F0, 0x20, new[] { "Read 5010", "Write 5110 42" }, DisplayName = "STA ($10),Y crossing a page")]
        public void IndirectIndexed_DoesTheSame(byte opcode, int pointer, int index, string[] expected)
        {
            var mapper = new RecordingCartridge(opcode, 0x10);
            var cpu = new Core(mapper) { A = 0x42, Y = (byte)index };
            cpu.CPUMemory.WriteByte(0x10, (byte)pointer);
            cpu.CPUMemory.WriteByte(0x11, (byte)(pointer >> 8));

            cpu.Tick();

            CollectionAssert.AreEqual(expected, mapper.Log);
        }

        /// <summary>
        ///     Instructions that change a value write the original one back while they're working on the new one
        /// </summary>
        [TestMethod]
        [DataRow((byte)0xEE, "12", DisplayName = "INC")]
        [DataRow((byte)0xCE, "10", DisplayName = "DEC")]
        [DataRow((byte)0x0E, "22", DisplayName = "ASL")]
        [DataRow((byte)0x4E, "08", DisplayName = "LSR")]
        [DataRow((byte)0x2E, "22", DisplayName = "ROL")]
        [DataRow((byte)0x6E, "08", DisplayName = "ROR")]
        [DataRow((byte)0xEF, "12", DisplayName = "ISB")]
        [DataRow((byte)0xCF, "10", DisplayName = "DCP")]
        [DataRow((byte)0x0F, "22", DisplayName = "SLO")]
        [DataRow((byte)0x4F, "08", DisplayName = "SRE")]
        [DataRow((byte)0x2F, "22", DisplayName = "RLA")]
        [DataRow((byte)0x6F, "08", DisplayName = "RRA")]
        public void ReadModifyWrite_WritesTwice(byte opcode, string result) =>
            AssertAccesses(opcode, 0x5000, 0x00, ["Read 5000", "Write 5000 11", $"Write 5000 {result}"]);

        [TestMethod]
        [DataRow(0x05, new[] { "Read 50F5", "Read 50F5", "Write 50F5 11", "Write 50F5 12" })]
        [DataRow(0x20, new[] { "Read 5010", "Read 5110", "Write 5110 11", "Write 5110 12" })]
        public void ReadModifyWrite_Indexed_AlsoReadsFirst(int index, string[] expected) =>
            AssertAccesses(0xFE, 0x50F0, index, expected);

        private static void AssertAccesses(byte opcode, int address, int index, string[] expected)
        {
            var mapper = new RecordingCartridge(opcode, (byte)address, (byte)(address >> 8));
            var cpu = new Core(mapper) { A = 0x42, X = (byte)index, Y = (byte)index };

            cpu.Tick();

            CollectionAssert.AreEqual(expected, mapper.Log);
        }

        /// <summary>
        ///     Has a program at $C000, and keeps track of each access below $8000. Reading from there returns $11.
        /// </summary>
        private class RecordingCartridge(params byte[] program)
            : MapperBase(new byte[0x8000], null, NametableMirroring.Horizontal)
        {
            public List<string> Log { get; } = [];

            public override byte ReadByte(int offset)
            {
                if (offset >= 0x8000)
                    return offset >= 0xC000 && offset < 0xC000 + program.Length ? program[offset - 0xC000] : (byte)0;

                Log.Add($"Read {offset:X4}");
                return 0x11;
            }

            public override void WriteByte(int offset, byte data) => Log.Add($"Write {offset:X4} {data:X2}");
        }
    }
}
