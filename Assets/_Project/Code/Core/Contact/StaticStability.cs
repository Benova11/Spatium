using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The reference <see cref="IStaticStability"/>. The pads (uncompressed) and the centre of mass are projected on the plane
    /// normal to up; the support polygon is their convex hull (Andrew's monotone chain, counter-clockwise); the margin is the
    /// smallest signed distance from the projected CoM to its edges; the height is the CoM's height above the mean pad along
    /// up. Allocation-free once warm.
    /// </summary>
    public sealed class StaticStability : IStaticStability
    {
        readonly ILandingGearReader _gear;
        readonly IMassProperties _mass;
        double[] _x = new double[8], _y = new double[8];
        int[] _order = new int[8], _hull = new int[17];

        public StaticStability(ILandingGearReader gear, IMassProperties mass)
        {
            _gear = gear;
            _mass = mass;
        }

        public double TipLimit(VehicleState vehicle, double time) =>
            TryEvaluate(vehicle, Vector3d.UnitZ, time, out double margin, out double height) ? System.Math.Atan2(margin, height) : double.PositiveInfinity;

        public bool TryEvaluate(VehicleState vehicle, Vector3d up, double time, out double margin, out double height)
        {
            margin = height = 0;
            Vector3d e1 = System.Math.Abs(up.X) < 0.9 ? Vector3d.Cross(up, Vector3d.UnitX).Normalized : Vector3d.Cross(up, Vector3d.UnitY).Normalized;
            Vector3d e2 = Vector3d.Cross(up, e1);
            int n = 0;
            double padHeight = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (!_gear.TryGetLeg(part, out LandingLegModuleDefinition leg, out ILandingLegModuleReader state) || !_gear.IsDown(leg, state, time))
                {
                    continue;
                }

                Vector3d pad = part.Position + part.Rotation.Rotate(leg.FootPosition);
                Ensure(n + 1);
                _x[n] = Vector3d.Dot(pad, e1);
                _y[n] = Vector3d.Dot(pad, e2);
                padHeight += Vector3d.Dot(pad, up);
                n++;
            }

            if (n < 3)
            {
                return false;
            }

            Vector3d com = _mass.Get(vehicle).CentreOfMass;
            double cx = Vector3d.Dot(com, e1), cy = Vector3d.Dot(com, e2);
            height = Vector3d.Dot(com, up) - padHeight / n;
            int hull = ConvexHull(n);
            margin = double.PositiveInfinity;
            for (int k = 0; k < hull; k++)
            {
                int a = _hull[k], b = _hull[(k + 1) % hull];
                double ex = _x[b] - _x[a], ey = _y[b] - _y[a];
                double length = System.Math.Sqrt(ex * ex + ey * ey);
                // Counter-clockwise hull: the interior is to the left of each edge.
                double distance = (ex * (cy - _y[a]) - ey * (cx - _x[a])) / length;
                margin = System.Math.Min(margin, distance);
            }

            return hull >= 3;
        }

        /// <summary>Andrew's monotone chain over the first n points; writes the hull's indices (CCW) to _hull, returns its size.</summary>
        int ConvexHull(int n)
        {
            for (int i = 0; i < n; i++)
            {
                _order[i] = i;
            }

            // Insertion sort by (x, y): n is small (the legs).
            for (int i = 1; i < n; i++)
            {
                int key = _order[i];
                int j = i - 1;
                while (j >= 0 && (_x[_order[j]] > _x[key] || (_x[_order[j]] == _x[key] && _y[_order[j]] > _y[key])))
                {
                    _order[j + 1] = _order[j];
                    j--;
                }

                _order[j + 1] = key;
            }

            int k = 0;
            for (int i = 0; i < n; i++)
            {
                while (k >= 2 && Cross(_hull[k - 2], _hull[k - 1], _order[i]) <= 0) k--;
                _hull[k++] = _order[i];
            }

            for (int i = n - 2, lower = k + 1; i >= 0; i--)
            {
                while (k >= lower && Cross(_hull[k - 2], _hull[k - 1], _order[i]) <= 0) k--;
                _hull[k++] = _order[i];
            }

            return k - 1;
        }

        double Cross(int o, int a, int b) => (_x[a] - _x[o]) * (_y[b] - _y[o]) - (_y[a] - _y[o]) * (_x[b] - _x[o]);

        void Ensure(int n)
        {
            if (_x.Length >= n)
            {
                return;
            }

            int size = System.Math.Max(n, _x.Length * 2);
            Array.Resize(ref _x, size);
            Array.Resize(ref _y, size);
            Array.Resize(ref _order, size);
            Array.Resize(ref _hull, 2 * size + 1);
        }
    }
}
