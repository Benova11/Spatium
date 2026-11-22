using System;
using Spatium.Core.Math;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// A body's land/sea mask (immutable plain data; M5 brief §G): an equirectangular grid of cells, one bit each, 1 = water. Cell
    /// (row r, column c) is centred at latitude <see cref="FirstLatitude"/> + r·<see cref="LatitudeStep"/> and longitude
    /// <see cref="FirstLongitude"/> + c·<see cref="LongitudeStep"/> (rad, body-fixed, east-positive; rows north to south when the
    /// latitude step is negative); a row is ⌈columns/8⌉ bytes, bit c%8 of byte c/8 (least significant first). A place reads the cell
    /// it falls in (nearest centre; longitude wraps, latitude clamps at the poles).
    /// </summary>
    public sealed class LandSeaMask
    {
        readonly byte[] _bits;
        readonly int _rowBytes;

        public LandSeaMask(int columns, int rows, double firstLatitude, double firstLongitude, double latitudeStep, double longitudeStep, byte[] bits)
        {
            if (columns < 1 || rows < 1 || !(latitudeStep != 0) || !(longitudeStep > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(columns), "A mask needs cells and non-zero steps.");
            }

            _rowBytes = (columns + 7) / 8;
            if (bits == null || bits.Length != (long)_rowBytes * rows)
            {
                throw new ArgumentException($"A {columns} × {rows} mask holds {_rowBytes * rows} bytes.", nameof(bits));
            }

            Columns = columns;
            Rows = rows;
            FirstLatitude = firstLatitude;
            FirstLongitude = firstLongitude;
            LatitudeStep = latitudeStep;
            LongitudeStep = longitudeStep;
            _bits = bits;
        }

        public int Columns { get; }
        public int Rows { get; }

        /// <summary>Latitude of row 0's cell centres, rad.</summary>
        public double FirstLatitude { get; }

        /// <summary>Longitude of column 0's cell centres, rad.</summary>
        public double FirstLongitude { get; }

        /// <summary>Latitude from one row to the next, rad.</summary>
        public double LatitudeStep { get; }

        /// <summary>Longitude from one column to the next, rad.</summary>
        public double LongitudeStep { get; }

        /// <summary>True when the cell at <paramref name="latitude"/>, <paramref name="longitude"/> (rad) is water.</summary>
        public bool IsWater(double latitude, double longitude)
        {
            int row = (int)System.Math.Round((latitude - FirstLatitude) / LatitudeStep);
            row = row < 0 ? 0 : row >= Rows ? Rows - 1 : row;
            double turns = MathD.WrapTwoPi(longitude - FirstLongitude) / LongitudeStep;
            int column = (int)System.Math.Round(turns) % Columns;
            return (_bits[row * _rowBytes + (column >> 3)] & (1 << (column & 7))) != 0;
        }

        /// <summary>The share of cells that are water (a data check: Earth ≈ 0.71).</summary>
        public double WaterFraction()
        {
            long water = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Columns; c++)
                {
                    water += (_bits[r * _rowBytes + (c >> 3)] >> (c & 7)) & 1;
                }
            }

            return (double)water / ((long)Rows * Columns);
        }
    }
}
