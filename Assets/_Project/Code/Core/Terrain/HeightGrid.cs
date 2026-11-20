using System;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// An equirectangular grid of heights (M4 brief §E), immutable: samples are 16-bit integers DN, height = offset + scale·DN
    /// metres above the body's reference radius (the encoding of NASA LOLA LDEM products, scale 0.5 m), arriving as a plain
    /// array from the engine side (Core reads no files). <see cref="Sample"/> interpolates with the bicubic Catmull-Rom kernel
    /// (<see cref="CatmullRom"/>): C¹ across cell borders, exact for quadratics in (row, column), with the analytic gradient.
    /// <para>Outside the samples: a grid spanning 2π of longitude wraps east–west; one spanning pole to pole with pixel-centred
    /// rows continues across each pole (row −1 is row 0 half-way round the parallel), so the stencil is complete everywhere;
    /// any other grid repeats its edge samples (use <see cref="InteriorMargin"/> to stay where the stencil is complete).</para>
    /// <para>Band maxima (rails floor): for every row interval the upper bound M + (9/32)(M − m) of the interpolant over each
    /// 4 × 4 stencil is precomputed once, so <see cref="MaxHeight(double, double)"/> is an upper bound that never undercuts the
    /// interpolated surface. Queries are allocation-free and deterministic.</para>
    /// </summary>
    public sealed class HeightGrid
    {
        readonly short[] _samples;
        readonly int _columns, _rows;
        readonly bool _wraps, _poles;
        readonly double _scale, _offset;

        // _bands[k]: upper bound of the interpolant for rows in [k − 1, k) (k = 0 … rows).
        readonly double[] _bands;

        public HeightGrid(HeightGridLayout layout, short[] samples, double scale, double offset)
        {
            if (samples == null || samples.Length != layout.Columns * layout.Rows)
                throw new ArgumentException("The samples must be columns × rows, row-major.", nameof(samples));
            if (!(scale > 0)) throw new ArgumentOutOfRangeException(nameof(scale));
            Layout = layout;
            _samples = samples;
            _columns = layout.Columns;
            _rows = layout.Rows;
            _wraps = layout.WrapsLongitude;
            _poles = layout.SpansPoles;
            _scale = scale;
            _offset = offset;
            _bands = new double[_rows + 1];
            HighestHeight = BuildBands();
        }

        public HeightGridLayout Layout { get; }

        /// <summary>Metres per DN.</summary>
        public double Scale => _scale;

        /// <summary>Height of DN 0, m.</summary>
        public double Offset => _offset;

        /// <summary>An upper bound of the interpolated height anywhere, m.</summary>
        public double HighestHeight { get; }

        /// <summary>The continuous column coordinate of <paramref name="longitude"/> (wrapped into [0, columns) for a wrapping grid).</summary>
        public double ColumnOf(double longitude)
        {
            double u = (longitude - Layout.FirstLongitude) / Layout.LongitudeStep;
            return _wraps ? u - _columns * System.Math.Floor(u / _columns) : u;
        }

        /// <summary>The continuous row coordinate of <paramref name="latitude"/>.</summary>
        public double RowOf(double latitude) => (latitude - Layout.FirstLatitude) / Layout.LatitudeStep;

        /// <summary>
        /// How far (in cells) the place is inside the region where the 4 × 4 stencil uses only real samples, along columns and
        /// along rows (negative outside). A wrapping grid has no column edge (+∞), a pole-spanning one no row edge.
        /// </summary>
        public void InteriorMargin(double latitude, double longitude, out double columns, out double rows)
        {
            double u = ColumnOf(longitude), v = RowOf(latitude);
            columns = _wraps ? double.PositiveInfinity : System.Math.Min(u - 1.0, _columns - 2.0 - u);
            rows = _poles ? double.PositiveInfinity : System.Math.Min(v - 1.0, _rows - 2.0 - v);
        }

        /// <summary>The interpolated height and its slopes at (<paramref name="latitude"/>, <paramref name="longitude"/>), rad.</summary>
        public HeightSample Sample(double latitude, double longitude)
        {
            // Beyond a non-continuing edge the coordinates clamp (the edge samples repeat); inside they are untouched.
            double u = ColumnOf(longitude), v = RowOf(latitude);
            double cu = System.Math.Floor(_wraps ? u : System.Math.Max(-2.0, System.Math.Min(u, _columns + 1.0)));
            double cv = System.Math.Floor(System.Math.Max(-2.0, System.Math.Min(v, _rows + 1.0)));
            int c0 = (int)cu, r0 = (int)cv;
            double tu = System.Math.Max(0.0, System.Math.Min(1.0, u - cu)), tv = System.Math.Max(0.0, System.Math.Min(1.0, v - cv));
            CatmullRom.Weights(tu, out double wu0, out double wu1, out double wu2, out double wu3);
            CatmullRom.Derivatives(tu, out double du0, out double du1, out double du2, out double du3);
            CatmullRom.Weights(tv, out double wv0, out double wv1, out double wv2, out double wv3);
            CatmullRom.Derivatives(tv, out double dv0, out double dv1, out double dv2, out double dv3);

            double h = 0, hu = 0, hv = 0;
            for (int j = 0; j < 4; j++)
            {
                int row = r0 - 1 + j;
                double s0 = Raw(row, c0 - 1), s1 = Raw(row, c0), s2 = Raw(row, c0 + 1), s3 = Raw(row, c0 + 2);
                double value = wu0 * s0 + wu1 * s1 + wu2 * s2 + wu3 * s3;
                double slope = du0 * s0 + du1 * s1 + du2 * s2 + du3 * s3;
                double wv = j == 0 ? wv0 : j == 1 ? wv1 : j == 2 ? wv2 : wv3;
                double dv = j == 0 ? dv0 : j == 1 ? dv1 : j == 2 ? dv2 : dv3;
                h += wv * value;
                hu += wv * slope;
                hv += dv * value;
            }

            return new HeightSample(_offset + _scale * h, _scale * hv / Layout.LatitudeStep, _scale * hu / Layout.LongitudeStep);
        }

        /// <summary>An upper bound of the interpolated height between two latitudes (rad, either order), m.</summary>
        public double MaxHeight(double latitudeA, double latitudeB)
        {
            double va = Clamp(RowOf(latitudeA)), vb = Clamp(RowOf(latitudeB));
            int first = (int)System.Math.Floor(System.Math.Min(va, vb)) + 1;
            int last = (int)System.Math.Floor(System.Math.Max(va, vb)) + 1;
            first = System.Math.Max(0, first);
            last = System.Math.Min(_rows, last);
            double max = double.NegativeInfinity;
            for (int k = first; k <= last; k++)
            {
                max = System.Math.Max(max, _bands[k]);
            }

            return max;
        }

        /// <summary>True when the latitude band overlaps the grid's rows.</summary>
        public bool Overlaps(double latitudeA, double latitudeB)
        {
            double va = RowOf(latitudeA), vb = RowOf(latitudeB);
            return System.Math.Max(va, vb) >= -1.0 && System.Math.Min(va, vb) <= _rows;
        }

        double Clamp(double v) => System.Math.Max(-1.0, System.Math.Min(_rows, v));

        /// <summary>Sample DN at (row, column) with the grid's continuation rules.</summary>
        int Dn(int row, int column)
        {
            if (_poles && (row < 0 || row >= _rows))
            {
                row = row < 0 ? -row - 1 : 2 * _rows - row - 1;
                column += _columns / 2;
            }

            row = row < 0 ? 0 : row >= _rows ? _rows - 1 : row;
            if (_wraps)
            {
                column %= _columns;
                column += column < 0 ? _columns : 0;
            }
            else
            {
                column = column < 0 ? 0 : column >= _columns ? _columns - 1 : column;
            }

            return _samples[row * _columns + column];
        }

        double Raw(int row, int column) => Dn(row, column);

        double BuildBands()
        {
            var columnMax = new int[_columns];
            var columnMin = new int[_columns];
            double overall = double.NegativeInfinity;
            for (int k = 0; k <= _rows; k++)
            {
                int r0 = k - 1;
                for (int c = 0; c < _columns; c++)
                {
                    int max = int.MinValue, min = int.MaxValue;
                    for (int j = -1; j <= 2; j++)
                    {
                        int dn = Dn(r0 + j, c);
                        max = System.Math.Max(max, dn);
                        min = System.Math.Min(min, dn);
                    }

                    columnMax[c] = max;
                    columnMin[c] = min;
                }

                double band = double.NegativeInfinity;
                for (int c0 = 0; c0 < _columns; c0++)
                {
                    int max = int.MinValue, min = int.MaxValue;
                    for (int i = -1; i <= 2; i++)
                    {
                        int c = c0 + i;
                        c = _wraps ? (c + _columns) % _columns : c < 0 ? 0 : c >= _columns ? _columns - 1 : c;
                        max = System.Math.Max(max, columnMax[c]);
                        min = System.Math.Min(min, columnMin[c]);
                    }

                    band = System.Math.Max(band, max + CatmullRom.OvershootFactor * (max - min));
                }

                _bands[k] = _offset + _scale * band;
                overall = System.Math.Max(overall, _bands[k]);
            }

            return overall;
        }
    }
}
