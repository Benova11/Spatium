using System;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The reference <see cref="IHeightGridDecoder"/>. SHG1, little-endian: the magic "SHG1", int32 columns, int32 rows, then
    /// float64 first-sample latitude and longitude (deg, centres of row 0 / column 0), latitude and longitude steps (deg per
    /// sample), scale (m per DN), offset (m) and datum radius (m); then rows × columns int16 samples, row-major. Height above
    /// the datum = offset + scale·DN. Angles become radians here.
    /// </summary>
    public sealed class HeightGridDecoder : IHeightGridDecoder
    {
        /// <summary>The header's length in bytes.</summary>
        public const int HeaderLength = 4 + 4 + 4 + 7 * 8;

        /// <summary>How far the grid's datum may differ from the body's reference radius, m (the LOLA datum is 1,737.4 km exactly).</summary>
        public const double DatumTolerance = 0.5;

        public HeightGrid Decode(byte[] data, double referenceRadius)
        {
            if (data == null || data.Length < HeaderLength || data[0] != (byte)'S' || data[1] != (byte)'H' || data[2] != (byte)'G' || data[3] != (byte)'1')
            {
                throw new FormatException("Not an SHG1 height grid.");
            }

            int columns = ReadInt32(data, 4);
            int rows = ReadInt32(data, 8);
            double degrees = System.Math.PI / 180.0;
            double firstLatitude = ReadDouble(data, 12) * degrees;
            double firstLongitude = ReadDouble(data, 20) * degrees;
            double latitudeStep = ReadDouble(data, 28) * degrees;
            double longitudeStep = ReadDouble(data, 36) * degrees;
            double scale = ReadDouble(data, 44);
            double offset = ReadDouble(data, 52);
            double datum = ReadDouble(data, 60);
            if (columns <= 0 || rows <= 0 || data.Length != HeaderLength + 2L * columns * rows)
            {
                throw new FormatException($"SHG1 size mismatch: {columns} × {rows} samples in {data.Length} bytes.");
            }

            if (!(System.Math.Abs(datum - referenceRadius) <= DatumTolerance))
            {
                throw new FormatException($"SHG1 datum {datum} m is not the body's reference radius {referenceRadius} m.");
            }

            var samples = new short[columns * rows];
            for (int i = 0, at = HeaderLength; i < samples.Length; i++, at += 2)
            {
                samples[i] = (short)(data[at] | (data[at + 1] << 8));
            }

            return new HeightGrid(new HeightGridLayout(columns, rows, firstLatitude, firstLongitude, latitudeStep, longitudeStep), samples, scale, offset);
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
