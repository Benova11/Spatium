using System;
using Spatium.Core.Math;
using Spatium.Core.Terrain;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// A coarse map of a height field's relief for culling (immutable once built): per 1° × 1° cell the lowest and highest
    /// ground, from samples every 0.25° widened by a margin for what falls between samples. The horizon test asks it how low the
    /// ground can be between the camera and a patch (<see cref="FloorProfile"/>) and how high inside a patch (<see cref="Highest"/>),
    /// instead of the body's global extremes — from the surface the horizon is kilometres away, not hundreds.
    /// </summary>
    public sealed class TerrainReliefMap
    {
        /// <summary>Cells per degree is one; rows run from the south pole.</summary>
        public const int Rows = 180, Columns = 360;

        const int SamplesPerCell = 4;
        const double Degree = Math.PI / 180.0;

        readonly float[] _low = new float[Rows * Columns];
        readonly float[] _high = new float[Rows * Columns];
        readonly Vector3d[] _centres = new Vector3d[Rows * Columns];

        /// <param name="margin">How far below the lowest and above the highest sample a cell's bounds go, m.</param>
        public TerrainReliefMap(BodyHeightField field, double margin)
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    double low = double.MaxValue, high = double.MinValue;
                    for (int j = 0; j <= SamplesPerCell; j++)
                    {
                        double latitude = (-90.0 + row + (double)j / SamplesPerCell) * Degree;
                        for (int i = 0; i <= SamplesPerCell; i++)
                        {
                            double longitude = (-180.0 + column + (double)i / SamplesPerCell) * Degree;
                            double h = field.Sample(latitude, longitude).Height;
                            low = Math.Min(low, h);
                            high = Math.Max(high, h);
                        }
                    }

                    int index = row * Columns + column;
                    _low[index] = (float)(low - margin);
                    _high[index] = (float)(high + margin);
                    double lat = (-89.5 + row) * Degree, lon = (-179.5 + column) * Degree;
                    _centres[index] = new Vector3d(Math.Cos(lat) * Math.Cos(lon), Math.Cos(lat) * Math.Sin(lon), Math.Sin(lat));
                }
            }
        }

        /// <summary>
        /// Fills <paramref name="floor"/>[k] with the lowest ground within (k + 1)° of <paramref name="direction"/> (body-fixed unit),
        /// m, k = 0 … floor.Length − 1 (a cell counts once any part of it is that close: its centre within (k + 1)° + 0.71°).
        /// </summary>
        public void FloorProfile(Vector3d direction, float[] floor)
        {
            for (int k = 0; k < floor.Length; k++)
            {
                floor[k] = float.MaxValue;
            }

            for (int index = 0; index < _low.Length; index++)
            {
                double angle = Math.Acos(MathD.Clamp(Vector3d.Dot(direction, _centres[index]), -1, 1)) / Degree - 0.71;
                int k = Math.Max(0, (int)Math.Ceiling(angle) - 1);
                if (k < floor.Length && _low[index] < floor[k])
                {
                    floor[k] = _low[index];
                }
            }

            for (int k = 1; k < floor.Length; k++)
            {
                floor[k] = Math.Min(floor[k], floor[k - 1]);
            }
        }

        /// <summary>The lowest and highest ground in the cells overlapping a latitude/longitude box (rad; the box may wrap in longitude), m.</summary>
        public void Range(double minLatitude, double maxLatitude, double minLongitude, double maxLongitude, out double lowest, out double highest)
        {
            int r0 = Math.Max(0, (int)Math.Floor(minLatitude / Degree + 90.0));
            int r1 = Math.Min(Rows - 1, (int)Math.Floor(maxLatitude / Degree + 90.0));
            int c0 = (int)Math.Floor(minLongitude / Degree + 180.0);
            int c1 = (int)Math.Floor(maxLongitude / Degree + 180.0);
            double low = double.MaxValue, high = double.MinValue;
            for (int row = r0; row <= r1; row++)
            {
                for (int column = c0; column <= c1; column++)
                {
                    int c = ((column % Columns) + Columns) % Columns;
                    low = Math.Min(low, _low[row * Columns + c]);
                    high = Math.Max(high, _high[row * Columns + c]);
                }
            }

            lowest = low;
            highest = high;
        }
    }
}
