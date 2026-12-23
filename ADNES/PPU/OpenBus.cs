namespace ADNES.PPU
{
    /// <summary>
    ///     The data bus between the CPU and the PPU registers
    ///
    ///     Its wires hold their charge for a while, so reading something that isn't connected returns the last value that was
    ///     on the bus. Each bit fades to 0 on its own.
    ///
    ///     https://www.nesdev.org/wiki/Open_bus_behavior#PPU_open_bus
    /// </summary>
    internal class OpenBus
    {
        /// <summary>
        ///     About 600 milliseconds, although it depends on the console and its temperature
        /// </summary>
        private const long CyclesUntilFaded = 3_221_591;

        private byte _value;
        private readonly long[] _lastDriven = new long[8];

        /// <summary>
        ///     Puts a value on the bus
        /// </summary>
        /// <param name="value"></param>
        /// <param name="connectedBits">Bits of the value that are connected, the others keep what's on the bus</param>
        /// <param name="cycle">Current PPU cycle</param>
        /// <returns>Every bit that's on the bus now</returns>
        public byte Drive(byte value, byte connectedBits, long cycle)
        {
            _value = (byte)((_value & ~connectedBits) | (value & connectedBits));

            for (var bit = 0; bit < 8; bit++)
            {
                if ((connectedBits & (1 << bit)) != 0)
                    _lastDriven[bit] = cycle;
                else if (cycle - _lastDriven[bit] > CyclesUntilFaded)
                    _value &= (byte)~(1 << bit);
            }

            return _value;
        }
    }
}
