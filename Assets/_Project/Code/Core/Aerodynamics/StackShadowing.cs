using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// The reference <see cref="IStackShadowing"/>. Each part is its bounding cylinder, taken along the vehicle axis
    /// (stated simplification: parts are stacked axially; a part turned off the axis is treated by its Z extent and its
    /// radius). In the vehicle-frame XY plane a part is a disc (centre = its placement's XY, radius = its radius; none for a
    /// stowed appendage, <see cref="AeroCoefficients.IsStowed"/>).
    /// <list type="bullet">
    /// <item><b>End faces.</b> A part's upper (+Z) face is shadowed by every other part that reaches further up (its top
    /// above this face), by the overlap of the two discs; the lower face likewise by parts reaching further down. A
    /// shadowing disc inside another shadowing disc counts once (nested parts); the exposed area is the disc area less
    /// the summed overlaps, at least 0 (partly overlapping shadows are not de-duplicated: a stated approximation that
    /// can only under-expose). So a nose-first stack shows its nose's full disc, a wider part
    /// behind a narrower one the annulus, and engines hanging in a wider part's wake nothing; flying tail-first the lower
    /// faces are the windward ones and the order reverses.</item>
    /// <item><b>Side.</b> The side is enclosed where a part whose disc contains this one's (centre offset + radius within
    /// its radius) spans the same Z (a payload inside its fairing, an engine sunk into a tank). The exposed length is the
    /// rest; its centre is where the side force acts.</item>
    /// </list>
    /// O(parts³) per call (a few thousand operations for a launcher); allocation-free once its scratch has grown to the largest vehicle.
    /// </summary>
    public sealed class StackShadowing : IStackShadowing
    {
        const double Tolerance = 1e-6;

        readonly IPartCatalog _parts;
        double[] _x = new double[32], _y = new double[32], _radius = new double[32], _bottom = new double[32], _top = new double[32];
        double[] _start = new double[32], _end = new double[32];

        public StackShadowing(IPartCatalog parts)
        {
            _parts = parts;
        }

        public void Compute(VehicleState vehicle, PartExposure[] into)
        {
            int n = vehicle.Parts.Count;
            if (into == null || into.Length < n)
            {
                throw new ArgumentException("The exposure buffer must hold every part.", nameof(into));
            }

            Grow(n);
            for (int i = 0; i < n; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                double axialZ = System.Math.Abs(part.Rotation.Rotate(Vector3d.UnitZ).Z);
                double half = axialZ * 0.5 * definition.Length + System.Math.Sqrt(System.Math.Max(0, 1 - axialZ * axialZ)) * definition.Radius;
                _x[i] = part.Position.X;
                _y[i] = part.Position.Y;
                // A stowed appendage is part of its host for the air: no disc of its own, so it shades and encloses nothing.
                _radius[i] = definition.StackRadius;
                _bottom[i] = part.Position.Z - half;
                _top[i] = part.Position.Z + half;
            }

            for (int i = 0; i < n; i++)
            {
                double disc = System.Math.PI * _radius[i] * _radius[i];
                double upperShadow = Shadow(i, n, Upward);
                double lowerShadow = Shadow(i, n, Downward);

                ExposedSide(i, n, out double length, out double centre);
                into[i] = new PartExposure(System.Math.Max(0, disc - upperShadow), System.Math.Max(0, disc - lowerShadow), length, centre);
            }
        }

        public PartExposure[] Exposure(VehicleState vehicle)
        {
            StackExposureCache cache = vehicle.Exposure;
            int n = vehicle.Parts.Count;
            if (cache.Valid && cache.Parts.Length >= n)
            {
                return cache.Parts;
            }

            if (cache.Parts.Length < n)
            {
                cache.Parts = new PartExposure[n];
            }

            Compute(vehicle, cache.Parts);
            cache.Valid = true;
            return cache.Parts;
        }

        const int Upward = 1, Downward = -1;

        /// <summary>
        /// The area of part i's end face (<paramref name="direction"/> +1 upper, −1 lower) in the shadow of the parts that reach
        /// beyond it that way: the sum of their disc overlaps with i, leaving out a shadowing disc that lies inside another
        /// shadowing disc (nested parts — a payload inside its fairing — shade once; ties go to the earlier part).
        /// </summary>
        double Shadow(int i, int n, int direction)
        {
            double shadow = 0;
            for (int j = 0; j < n; j++)
            {
                if (!Beyond(j, i, direction) || InsideAnotherShadow(i, j, n, direction))
                {
                    continue;
                }

                shadow += DiscOverlap(Distance(i, j), _radius[i], _radius[j]);
            }

            return shadow;
        }

        bool Beyond(int j, int i, int direction) =>
            j != i && (direction > 0 ? _top[j] > _top[i] + Tolerance : _bottom[j] < _bottom[i] - Tolerance);

        bool InsideAnotherShadow(int i, int j, int n, int direction)
        {
            for (int k = 0; k < n; k++)
            {
                if (k == j || !Beyond(k, i, direction) || Distance(j, k) + _radius[j] > _radius[k] + Tolerance)
                {
                    continue;
                }

                // j's disc lies within k's: k shades it already (equal discs: the earlier part shades).
                if (_radius[k] > _radius[j] + Tolerance || k < j)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The length of part i's side outside every part that encloses its disc, and that length's centre (Z).</summary>
        void ExposedSide(int i, int n, out double length, out double centre)
        {
            // Gather the Z intervals of enclosing parts, clipped to this part, sorted by start (insertion sort: n is small).
            int count = 0;
            for (int j = 0; j < n; j++)
            {
                if (j == i || Distance(i, j) + _radius[i] > _radius[j] + Tolerance)
                {
                    continue;
                }

                double start = System.Math.Max(_bottom[j], _bottom[i]);
                double end = System.Math.Min(_top[j], _top[i]);
                if (!(end > start))
                {
                    continue;
                }

                int k = count++;
                while (k > 0 && _start[k - 1] > start)
                {
                    _start[k] = _start[k - 1];
                    _end[k] = _end[k - 1];
                    k--;
                }

                _start[k] = start;
                _end[k] = end;
            }

            // Sweep the uncovered gaps from bottom to top.
            double cursor = _bottom[i];
            double moment = 0;
            length = 0;
            for (int k = 0; k < count; k++)
            {
                if (_start[k] > cursor)
                {
                    Gap(cursor, _start[k], ref length, ref moment);
                }

                cursor = System.Math.Max(cursor, _end[k]);
            }

            if (_top[i] > cursor)
            {
                Gap(cursor, _top[i], ref length, ref moment);
            }

            centre = length > 0 ? moment / length : 0.5 * (_bottom[i] + _top[i]);
        }

        static void Gap(double from, double to, ref double length, ref double moment)
        {
            double gap = to - from;
            length += gap;
            moment += gap * 0.5 * (from + to);
        }

        double Distance(int i, int j)
        {
            double dx = _x[i] - _x[j], dy = _y[i] - _y[j];
            return System.Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Area common to two discs of radii <paramref name="r1"/>, <paramref name="r2"/> whose centres are <paramref name="d"/> apart.</summary>
        static double DiscOverlap(double d, double r1, double r2)
        {
            if (d >= r1 + r2)
            {
                return 0;
            }

            double small = System.Math.Min(r1, r2);
            if (d <= System.Math.Abs(r1 - r2))
            {
                return System.Math.PI * small * small;
            }

            double a1 = System.Math.Acos(MathD.Clamp((d * d + r1 * r1 - r2 * r2) / (2 * d * r1), -1, 1));
            double a2 = System.Math.Acos(MathD.Clamp((d * d + r2 * r2 - r1 * r1) / (2 * d * r2), -1, 1));
            double k = (-d + r1 + r2) * (d + r1 - r2) * (d - r1 + r2) * (d + r1 + r2);
            return r1 * r1 * a1 + r2 * r2 * a2 - 0.5 * System.Math.Sqrt(System.Math.Max(0, k));
        }

        void Grow(int n)
        {
            if (_x.Length >= n)
            {
                return;
            }

            int size = System.Math.Max(n, _x.Length * 2);
            Array.Resize(ref _x, size);
            Array.Resize(ref _y, size);
            Array.Resize(ref _radius, size);
            Array.Resize(ref _bottom, size);
            Array.Resize(ref _top, size);
            Array.Resize(ref _start, size);
            Array.Resize(ref _end, size);
        }
    }
}
