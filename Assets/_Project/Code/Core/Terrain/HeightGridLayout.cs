using System;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The georeferencing of an equirectangular (simple-cylindrical) height grid: sample (row r, column c) sits at the
    /// centre latitude <see cref="FirstLatitude"/> + r·<see cref="LatitudeStep"/> and longitude <see cref="FirstLongitude"/> +
    /// c·<see cref="LongitudeStep"/> (rad, body-fixed, east-positive). Rows run north to south when the latitude step is
    /// negative (the PDS LDEM convention).
    /// </summary>
    public readonly struct HeightGridLayout
    {
        public HeightGridLayout(int columns, int rows, double firstLatitude, double firstLongitude, double latitudeStep, double longitudeStep)
        {
            if (columns < 4 || rows < 4) throw new ArgumentOutOfRangeException(nameof(columns), "A bicubic grid needs at least 4 × 4 samples.");
            if (!(latitudeStep != 0) || !(longitudeStep > 0)) throw new ArgumentOutOfRangeException(nameof(latitudeStep));
            Columns = columns;
            Rows = rows;
            FirstLatitude = firstLatitude;
            FirstLongitude = firstLongitude;
            LatitudeStep = latitudeStep;
            LongitudeStep = longitudeStep;
        }

        public int Columns { get; }
        public int Rows { get; }

        /// <summary>Latitude of row 0's sample centres, rad.</summary>
        public double FirstLatitude { get; }

        /// <summary>Longitude of column 0's sample centres, rad.</summary>
        public double FirstLongitude { get; }

        /// <summary>Latitude from one row to the next, rad (negative: north to south).</summary>
        public double LatitudeStep { get; }

        /// <summary>Longitude from one column to the next, rad (positive).</summary>
        public double LongitudeStep { get; }

        /// <summary>True when the columns span the full 2π of longitude (the grid wraps east–west).</summary>
        public bool WrapsLongitude => System.Math.Abs(Columns * LongitudeStep - 2.0 * System.Math.PI) < 1e-9;

        /// <summary>True when the rows span pole to pole with pixel-centred samples (the grid continues across each pole).</summary>
        public bool SpansPoles => WrapsLongitude && Columns % 2 == 0 && System.Math.Abs(Rows * System.Math.Abs(LatitudeStep) - System.Math.PI) < 1e-9;
    }
}
