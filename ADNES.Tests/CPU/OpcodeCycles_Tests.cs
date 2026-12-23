using System.Collections.Generic;
using System.Linq;
using ADNES.Cartridge.Mappers;
using ADNES.CPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.CPU
{
    /// <summary>
    ///     Unit Tests for the number of cycles of every supported opcode, documented or not
    ///     https://www.nesdev.org/wiki/6502_cycle_times
    /// </summary>
    [TestClass]
    public class OpcodeCycles_Tests
    {
        /// <summary>
        ///     Cycles for each opcode without crossing a page, and without taking the branch. 0 for the opcodes that
        ///     halt the CPU, which aren't supported.
        /// </summary>
        private static readonly int[] Cycles =
        [
            //0  1  2  3  4  5  6  7  8  9  A  B  C  D  E  F
              7, 6, 0, 8, 3, 3, 5, 5, 3, 2, 2, 2, 4, 4, 6, 6, //0
              2, 5, 0, 8, 4, 4, 6, 6, 2, 4, 2, 7, 4, 4, 7, 7, //1
              6, 6, 0, 8, 3, 3, 5, 5, 4, 2, 2, 2, 4, 4, 6, 6, //2
              2, 5, 0, 8, 4, 4, 6, 6, 2, 4, 2, 7, 4, 4, 7, 7, //3
              6, 6, 0, 8, 3, 3, 5, 5, 3, 2, 2, 2, 3, 4, 6, 6, //4
              2, 5, 0, 8, 4, 4, 6, 6, 2, 4, 2, 7, 4, 4, 7, 7, //5
              6, 6, 0, 8, 3, 3, 5, 5, 4, 2, 2, 2, 5, 4, 6, 6, //6
              2, 5, 0, 8, 4, 4, 6, 6, 2, 4, 2, 7, 4, 4, 7, 7, //7
              2, 6, 2, 6, 3, 3, 3, 3, 2, 2, 2, 2, 4, 4, 4, 4, //8
              2, 6, 0, 6, 4, 4, 4, 4, 2, 5, 2, 5, 5, 5, 5, 5, //9
              2, 6, 2, 6, 3, 3, 3, 3, 2, 2, 2, 2, 4, 4, 4, 4, //A
              2, 5, 0, 5, 4, 4, 4, 4, 2, 4, 2, 4, 4, 4, 4, 4, //B
              2, 6, 2, 8, 3, 3, 5, 5, 2, 2, 2, 2, 4, 4, 6, 6, //C
              2, 5, 0, 8, 4, 4, 6, 6, 2, 4, 2, 7, 4, 4, 7, 7, //D
              2, 6, 2, 8, 3, 3, 5, 5, 2, 2, 2, 2, 4, 4, 6, 6, //E
              2, 5, 0, 8, 4, 4, 6, 6, 2, 4, 2, 7, 4, 4, 7, 7  //F
        ];

        private static readonly byte[] Branches = [0x10, 0x30, 0x50, 0x70, 0x90, 0xB0, 0xD0, 0xF0];

        /// <summary>
        ///     Opcodes that take an extra cycle when indexing crosses a page, which are the ones that only read from memory
        /// </summary>
        private static readonly byte[] ExtraCycleOnPageCross =
        [
            0x1C, 0x1D, 0x3C, 0x3D, 0x5C, 0x5D, 0x7C, 0x7D, 0xBC, 0xBD, 0xDC, 0xDD, 0xFC, 0xFD, //Absolute,X
            0x19, 0x39, 0x59, 0x79, 0xB9, 0xBB, 0xBE, 0xBF, 0xD9, 0xF9,                         //Absolute,Y
            0x11, 0x31, 0x51, 0x71, 0xB1, 0xB3, 0xD1, 0xF1                                      //(Indirect),Y
        ];

        private static IEnumerable<object[]> SupportedOpcodes() =>
            Enumerable.Range(0, 0x100).Where(opcode => Cycles[opcode] != 0).Select(opcode => new object[] { opcode });

        private static IEnumerable<object[]> IndexedOpcodes() =>
            SupportedOpcodes().Where(row => ((int)row[0] & 0x1F) is 0x11 or 0x13 or >= 0x19 and not 0x1A);

        public static string DisplayName(System.Reflection.MethodInfo method, object[] row) => $"{method.Name} (${row[0]:X2})";

        [TestMethod]
        [DynamicData(nameof(SupportedOpcodes), DynamicDataSourceType.Method, DynamicDataDisplayName = nameof(DisplayName))]
        public void Tick_WithoutPageCross_ReturnsBaseCycles(int opcode)
        {
            //Operand is $0200, or $00 for opcodes with only one operand byte
            var cpu = new Core(new NROM([(byte)opcode, 0x00, 0x02], null));

            var cycles = cpu.Tick();

            //Branches take an extra cycle if they're taken, which depends on the flags at power-on
            if (Branches.Contains((byte)opcode))
                cycles -= opcode is 0x10 or 0x50 or 0x90 or 0xD0 ? 1 : 0;

            Assert.AreEqual(Cycles[opcode], cycles);
        }

        [TestMethod]
        [DynamicData(nameof(IndexedOpcodes), DynamicDataSourceType.Method, DynamicDataDisplayName = nameof(DisplayName))]
        public void Tick_WithPageCross_AddsCycleOnlyForReads(int opcode)
        {
            //Operand is $02FF for Absolute, or $FF for (Indirect),Y which points to $02FF. Both are then indexed by 1
            var cpu = new Core(new NROM([(byte)opcode, 0xFF, 0x02], null)) { X = 1, Y = 1 };
            cpu.CPUMemory.WriteByte(0x00FF, 0xFF);
            cpu.CPUMemory.WriteByte(0x0000, 0x02);

            var extraCycles = ExtraCycleOnPageCross.Contains((byte)opcode) ? 1 : 0;

            Assert.AreEqual(Cycles[opcode] + extraCycles, cpu.Tick());
        }
    }
}
