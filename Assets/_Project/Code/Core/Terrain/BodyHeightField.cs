using System;
using System.Collections.Generic;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// One body's DEM (brief §E): a base grid (global, e.g. LOLA LDEM_16) plus finer regional grids (e.g. an LDEM_256 tile
    /// around the landing region), each blended over the one before it. Inside a detail grid's complete-stencil region the
    /// weight is w = s(d_c/B)·s(d_r/B), with d_c, d_r the distances in cells to that region's column and row edges, B the
    /// blend width in cells and s(x) = 3x² − 2x³ (x clamped to [0, 1]; s′ vanishes at both ends), so
    /// h = (1 − w)·h_below + w·h_detail is C¹ wherever both are, and its gradient is
    /// (1 − w)∇h_below + w∇h_detail + (h_detail − h_below)∇w. Band maxima are the largest of the overlapping grids' bounds (a
    /// convex blend never exceeds both). Immutable, allocation-free, deterministic.
    /// </summary>
    public sealed class BodyHeightField
    {
        readonly HeightGrid _base;
        readonly HeightGrid[] _details;
        readonly double _blend;

        /// <param name="blendCells">B, cells of each detail grid; 1 ≤ B ≤ (its smaller dimension − 3)/2.</param>
        public BodyHeightField(HeightGrid baseGrid, IReadOnlyList<HeightGrid> details, double blendCells)
        {
            _base = baseGrid ?? throw new ArgumentNullException(nameof(baseGrid));
            _details = new HeightGrid[details?.Count ?? 0];
            for (int i = 0; i < _details.Length; i++)
            {
                HeightGrid detail = details[i];
                int smaller = System.Math.Min(detail.Layout.Columns, detail.Layout.Rows);
                if (!(blendCells >= 1) || blendCells > 0.5 * (smaller - 3)) throw new ArgumentOutOfRangeException(nameof(blendCells));
                _details[i] = detail;
            }

            _blend = blendCells;
            double max = _base.HighestHeight;
            for (int i = 0; i < _details.Length; i++)
            {
                max = System.Math.Max(max, _details[i].HighestHeight);
            }

            HighestHeight = max;
        }

        /// <summary>An upper bound of the height anywhere, m.</summary>
        public double HighestHeight { get; }

        /// <summary>Height and slopes at (<paramref name="latitude"/>, <paramref name="longitude"/>), rad.</summary>
        public HeightSample Sample(double latitude, double longitude)
        {
            HeightSample below = _base.Sample(latitude, longitude);
            double h = below.Height, dLat = below.DLatitude, dLon = below.DLongitude;
            for (int i = 0; i < _details.Length; i++)
            {
                HeightGrid detail = _details[i];
                if (!Weight(detail, latitude, longitude, out double w, out double wLat, out double wLon))
                {
                    continue;
                }

                HeightSample fine = detail.Sample(latitude, longitude);
                double jump = fine.Height - h;
                dLat = (1.0 - w) * dLat + w * fine.DLatitude + jump * wLat;
                dLon = (1.0 - w) * dLon + w * fine.DLongitude + jump * wLon;
                h += w * jump;
            }

            return new HeightSample(h, dLat, dLon);
        }

        /// <summary>
        /// The sample spacing the field has at a place, rad of latitude (read-only; for presentation: what scale of relief the data
        /// resolve there): the base grid's, blended toward each detail grid's by that grid's weight.
        /// </summary>
        public double SampleSpacingAt(double latitude, double longitude)
        {
            double spacing = System.Math.Abs(_base.Layout.LatitudeStep);
            for (int i = 0; i < _details.Length; i++)
            {
                if (Weight(_details[i], latitude, longitude, out double w, out _, out _))
                {
                    spacing += w * (System.Math.Abs(_details[i].Layout.LatitudeStep) - spacing);
                }
            }

            return spacing;
        }

        /// <summary>An upper bound of the height between two latitudes (rad, either order), m.</summary>
        public double MaxHeightInBand(double latitudeA, double latitudeB)
        {
            double max = _base.MaxHeightInBand(latitudeA, latitudeB);
            for (int i = 0; i < _details.Length; i++)
            {
                if (_details[i].Overlaps(latitudeA, latitudeB))
                {
                    max = System.Math.Max(max, _details[i].MaxHeightInBand(latitudeA, latitudeB));
                }
            }

            return max;
        }

        /// <summary>The detail's blend weight and its latitude/longitude derivatives; false where it is 0.</summary>
        bool Weight(HeightGrid detail, double latitude, double longitude, out double w, out double wLat, out double wLon)
        {
            HeightGridLayout layout = detail.Layout;
            double u = detail.ColumnOf(longitude), v = detail.RowOf(latitude);
            double fromWest = u - 1.0, fromEast = layout.Columns - 2.0 - u;
            double fromFirst = v - 1.0, fromLast = layout.Rows - 2.0 - v;
            double dc = System.Math.Min(fromWest, fromEast), dr = System.Math.Min(fromFirst, fromLast);
            if (!(dc > 0) || !(dr > 0))
            {
                w = wLat = wLon = 0;
                return false;
            }

            Smooth(dc / _blend, out double sc, out double sc1);
            Smooth(dr / _blend, out double sr, out double sr1);
            w = sc * sr;
            // d(dc)/du = ±1 (nearer edge), du/dλ = 1/Δλ; likewise rows in latitude.
            wLon = sc1 / _blend * (fromWest < fromEast ? 1.0 : -1.0) / layout.LongitudeStep * sr;
            wLat = sr1 / _blend * (fromFirst < fromLast ? 1.0 : -1.0) / layout.LatitudeStep * sc;
            return w > 0;
        }

        static void Smooth(double x, out double s, out double ds)
        {
            if (x >= 1.0)
            {
                s = 1.0;
                ds = 0.0;
                return;
            }

            s = x * x * (3.0 - 2.0 * x);
            ds = 6.0 * x * (1.0 - x);
        }
    }
}
