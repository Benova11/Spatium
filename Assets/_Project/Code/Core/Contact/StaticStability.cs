using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The reference <see cref="IStaticStability"/>. The pads (uncompressed) and the centre of mass are projected on the plane
    /// normal to up; the support polygon is their convex hull (Andrew's monotone chain, counter-clockwise); the margin is the
    /// smallest signed distance from the projected CoM to its edges; the height is the CoM's height above the mean pad along
    /// up. Allocation-free once warm.
    /// <para><b>Compliant tip angle</b> (<see cref="TipLimit"/>; T10 astrodynamics review): on a slope α the legs' springs let the
    /// vehicle lean a further Δθ — the moment balance of the CoM's weight against the pads' vertical springs about the tipping
    /// direction n̂ (small strokes, all pads loaded): Δθ(α) = m·g·h·sin α / (K − m·g·h·cos α), K = Σ k_i·d_i², d_i the pad's
    /// distance from the pads' centroid along n̂ (four pads of stiffness k on radius R_p: K = 2·k·R_p², whatever the heading). It
    /// tips when the total lean reaches the rigid angle: α + Δθ(α) = atan(margin/h), solved for α by bisection (the left side
    /// grows with α); 0 when K ≤ m·g·h (it cannot stand at all). n̂ is the nearest edge's outward normal; g = μ/r² of the
    /// reference body at the vehicle.</para>
    /// </summary>
    public sealed class StaticStability : IStaticStability
    {
        const int Bisections = 60;

        readonly ILandingGearReader _gear;
        readonly IMassProperties _mass;
        readonly IBodyCatalog _bodies;
        double[] _x = new double[8], _y = new double[8], _k = new double[8];
        int[] _order = new int[8], _hull = new int[17];
        double _edgeX, _edgeY, _stiffness;

        public StaticStability(ILandingGearReader gear, IMassProperties mass, IBodyCatalog bodies)
        {
            _gear = gear;
            _mass = mass;
            _bodies = bodies;
        }

        public double RigidTipLimit(VehicleState vehicle, double time) =>
            TryEvaluate(vehicle, Vector3d.UnitZ, time, out double margin, out double height) ? System.Math.Atan2(margin, height) : double.PositiveInfinity;

        public double TipLimit(VehicleState vehicle, double time)
        {
            if (!TryEvaluate(vehicle, Vector3d.UnitZ, time, out double margin, out double height))
            {
                return double.PositiveInfinity;
            }

            double rigid = System.Math.Atan2(margin, height);
            double gravity = _bodies.Get(vehicle.ReferenceBody).GravitationalParameter / vehicle.Position.SqrMagnitude;
            return CompliantTipAngle(rigid, _mass.Get(vehicle).Mass * gravity * height, RotationalStiffness());
        }

        /// <summary>
        /// The slope α on which a vehicle of rigid tip angle <paramref name="rigid"/> (rad), weight-moment m·g·h
        /// (<paramref name="weightMoment"/>, N·m) and stance stiffness K (<paramref name="stiffness"/>, N·m/rad) tips:
        /// α + Δθ(α) = rigid, Δθ(α) = m·g·h·sin α/(K − m·g·h·cos α).
        /// </summary>
        public static double CompliantTipAngle(double rigid, double weightMoment, double stiffness)
        {
            if (!(rigid > 0) || !(stiffness > weightMoment))
            {
                return 0.0;
            }

            double low = 0.0, high = rigid;
            for (int i = 0; i < Bisections; i++)
            {
                double mid = 0.5 * (low + high);
                double total = mid + Lean(mid, weightMoment, stiffness);
                if (total < rigid)
                {
                    low = mid;
                }
                else
                {
                    high = mid;
                }
            }

            return 0.5 * (low + high);
        }

        /// <summary>The springs' extra lean on slope <paramref name="slope"/>: Δθ = m·g·h·sin α/(K − m·g·h·cos α), rad (+∞ when the stance cannot hold).</summary>
        public static double Lean(double slope, double weightMoment, double stiffness)
        {
            double denominator = stiffness - weightMoment * System.Math.Cos(slope);
            return denominator > 0 ? weightMoment * System.Math.Sin(slope) / denominator : double.PositiveInfinity;
        }

        /// <summary>K = Σ k_i·((p_i − c)·n̂)² over the pads of the last evaluation, n̂ its nearest edge's outward normal.</summary>
        double RotationalStiffness() => _stiffness;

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
                _k[n] = leg.SpringStiffness;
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
                if (distance < margin)
                {
                    margin = distance;
                    // The outward normal (to the right of a CCW edge).
                    _edgeX = ey / length;
                    _edgeY = -ex / length;
                }
            }

            double meanX = 0, meanY = 0;
            for (int i = 0; i < n; i++)
            {
                meanX += _x[i];
                meanY += _y[i];
            }

            meanX /= n;
            meanY /= n;
            _stiffness = 0;
            for (int i = 0; i < n; i++)
            {
                double d = (_x[i] - meanX) * _edgeX + (_y[i] - meanY) * _edgeY;
                _stiffness += _k[i] * d * d;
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
            Array.Resize(ref _k, size);
            Array.Resize(ref _order, size);
            Array.Resize(ref _hull, 2 * size + 1);
        }
    }
}
