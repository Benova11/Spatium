using System;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The reference <see cref="ILandSeaMaskDecoder"/>. SLM1, little-endian (written by <c>tools/art/landsea_convert.py</c>): the magic
    /// "SLM1", int32 columns, int32 rows, float64 first cell-centre latitude and longitude (deg), latitude and longitude steps (deg
    /// per cell); then rows × ⌈columns/8⌉ bytes of bits, row-major, least significant bit first, 1 = water. Angles become radians.
    /// </summary>
    public sealed class LandSeaMaskDecoder : ILandSeaMaskDecoder
    {
        /// <summary>The header's length in bytes.</summary>
        public const int HeaderLength = 4 + 4 + 4 + 4 * 8;

        public LandSeaMask Decode(byte[] data)
        {
            if (data == null || data.Length < HeaderLength || data[0] != (byte)'S' || data[1] != (byte)'L' || data[2] != (byte)'M' || data[3] != (byte)'1')
            {
                throw new FormatException("Not an SLM1 land/sea mask.");
            }

            int columns = ReadInt32(data, 4);
            int rows = ReadInt32(data, 8);
            double degrees = System.Math.PI / 180.0;
            int rowBytes = (columns + 7) / 8;
            if (columns <= 0 || rows <= 0 || data.Length != HeaderLength + (long)rowBytes * rows)
            {
                throw new FormatException($"SLM1 size mismatch: {columns} × {rows} cells in {data.Length} bytes.");
            }

            var bits = new byte[rowBytes * rows];
            Array.Copy(data, HeaderLength, bits, 0, bits.Length);
            return new LandSeaMask(columns, rows, ReadDouble(data, 12) * degrees, ReadDouble(data, 20) * degrees, ReadDouble(data, 28) * degrees,
                ReadDouble(data, 36) * degrees, bits);
        }

        static int ReadInt32(byte[] data, int at) => data[at] | (data[at + 1] << 8) | (data[at + 2] << 16) | (data[at + 3] << 24);

        static double ReadDouble(byte[] data, int at)
        {
            long bits = 0;
            for (int i = 7; i >= 0; i--)
            {
                bits = (bits << 8) | data[at + i];
            }

            return BitConverter.Int64BitsToDouble(bits);
        }
    }
}
