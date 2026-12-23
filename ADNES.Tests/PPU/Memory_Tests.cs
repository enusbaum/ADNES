using ADNES.Cartridge.Mappers;
using ADNES.Cartridge.Mappers.Enums;
using ADNES.PPU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADNES.Tests.PPU
{
    /// <summary>
    ///     Unit Tests for the PPU memory map
    ///     https://wiki.nesdev.com/w/index.php/PPU_memory_map
    /// </summary>
    [TestClass]
    public class Memory_Tests
    {
        private static Memory CreateMemory(NametableMirroring mirroring) => new(new NROM(new byte[1], null, mirroring));

        /// <summary>
        ///     Verifies which of the four logical nametables share memory with the one being written to
        /// </summary>
        private static void AssertMirroring(NametableMirroring mirroring, int writeOffset, params int[] expectedMirrors)
        {
            //The offsets within a nametable cover its first and last byte, and either side of a multiple of 400
            foreach (var offset in new[] { 0x000, 0x001, 0x18F, 0x190, 0x3BF, 0x3FF })
            {
                var memory = CreateMemory(mirroring);
                memory.WriteByte(writeOffset + offset, 0x5A);

                foreach (var nametable in new[] { 0x2000, 0x2400, 0x2800, 0x2C00 })
                {
                    byte expected = 0x00;
                    foreach (var mirror in expectedMirrors)
                        if (mirror == nametable) expected = 0x5A;

                    Assert.AreEqual(expected, memory.ReadByte(nametable + offset), $"{mirroring}: wrote ${writeOffset + offset:X4}, read ${nametable + offset:X4}");
                }
            }
        }

        [TestMethod]
        [DataRow(0x2000)]
        [DataRow(0x2400)]
        [DataRow(0x2800)]
        [DataRow(0x2C00)]
        public void SingleUpper_AllNametablesShareMemory(int offset) =>
            AssertMirroring(NametableMirroring.SingleUpper, offset, 0x2000, 0x2400, 0x2800, 0x2C00);

        [TestMethod]
        [DataRow(0x2000)]
        [DataRow(0x2C00)]
        public void SingleLower_AllNametablesShareMemory(int offset) =>
            AssertMirroring(NametableMirroring.SingleLower, offset, 0x2000, 0x2400, 0x2800, 0x2C00);

        [TestMethod]
        [DataRow(0x2000, 0x2000, 0x2400)]
        [DataRow(0x2400, 0x2000, 0x2400)]
        [DataRow(0x2800, 0x2800, 0x2C00)]
        [DataRow(0x2C00, 0x2800, 0x2C00)]
        public void Horizontal_LeftAndRightNametablesShareMemory(int offset, int mirror1, int mirror2) =>
            AssertMirroring(NametableMirroring.Horizontal, offset, mirror1, mirror2);

        [TestMethod]
        [DataRow(0x2000, 0x2000, 0x2800)]
        [DataRow(0x2400, 0x2400, 0x2C00)]
        [DataRow(0x2800, 0x2000, 0x2800)]
        [DataRow(0x2C00, 0x2400, 0x2C00)]
        public void Vertical_TopAndBottomNametablesShareMemory(int offset, int mirror1, int mirror2) =>
            AssertMirroring(NametableMirroring.Vertical, offset, mirror1, mirror2);

        [TestMethod]
        public void SingleUpper_EveryByteOfTheNametableIsDistinct()
        {
            var memory = CreateMemory(NametableMirroring.SingleUpper);

            for (var i = 0; i < 0x400; i++)
                memory.WriteByte(0x2000 + i, (byte)(i / 5));

            for (var i = 0; i < 0x400; i++)
                Assert.AreEqual((byte)(i / 5), memory.ReadByte(0x2000 + i), $"${0x2000 + i:X4}");
        }
    }
}
