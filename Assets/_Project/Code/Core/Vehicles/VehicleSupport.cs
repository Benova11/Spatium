using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The reference <see cref="IVehicleSupport"/>: the parts with an unreleased launch clamp
    /// (<see cref="IVehicleModuleQuery.IsClamping"/>) if the vehicle has one, else the parts that carried ground load in the
    /// Contact phase's last evaluation (<see cref="VehicleState.GroundContact"/>: the legs a landed vehicle settled on), else
    /// (a vehicle placed on the ground directly, or restored from a save) the parts whose lowest point is within
    /// <see cref="SupportTolerance"/> of the vehicle's lowest point along the local vertical (<see cref="IVehicleExtents"/>:
    /// the ones in ground contact). <b>Up</b> is defined here once: opposite the vehicle's gravity sample
    /// (<see cref="ForceAccumulator.GravityAcceleration"/>), or, before its first sample, the radial direction from its
    /// reference body's centre — both in the vehicle frame. With neither (a detached vehicle with no gravity at the origin)
    /// only clamps can carry it.
    /// </summary>
    public sealed class VehicleSupport : IVehicleSupport
    {
        /// <summary>Parts whose lowest point is within this of the vehicle's lowest (along up) share a held vehicle's support, m.</summary>
        public const double SupportTolerance = 0.1;

        readonly IVehicleModuleQuery _modules;
        readonly IVehicleExtents _extents;

        public VehicleSupport(IVehicleModuleQuery modules, IVehicleExtents extents)
        {
            _modules = modules;
            _extents = extents;
        }

        public int MarkSupported(VehicleState vehicle, bool[] supported)
        {
            List<PartState> parts = vehicle.Parts;
            int n = parts.Count;
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                supported[i] = _modules.IsClamping(parts[i]);
                count += supported[i] ? 1 : 0;
            }

            if (count > 0)
            {
                return count;
            }

            // Settled on the ground: the parts that carried ground load when it was last evaluated (the legs it stands on).
            GroundContact contact = vehicle.GroundContact;
            for (int i = 0; i < n && contact.Count > 0; i++)
            {
                supported[i] = contact.Carries(parts[i].InstanceId);
                count += supported[i] ? 1 : 0;
            }

            if (count > 0)
            {
                return count;
            }

            Vector3d up = Up(vehicle);
            if (!(up.SqrMagnitude > 0))
            {
                return 0;
            }

            double lowest = _extents.LowestPoint(parts, up);
            for (int i = 0; i < n; i++)
            {
                supported[i] = _extents.LowestPoint(parts[i], up) <= lowest + SupportTolerance;
                count += supported[i] ? 1 : 0;
            }

            return count;
        }

        /// <summary>The local vertical in the vehicle frame (unit), or zero when there is none.</summary>
        static Vector3d Up(VehicleState vehicle)
        {
            Vector3d away = -vehicle.Forces.GravityAcceleration;
            if (!(away.SqrMagnitude > 0))
            {
                away = vehicle.Position;
            }

            return away.SqrMagnitude > 0 ? vehicle.Attitude.Inverse.Rotate(away.Normalized) : Vector3d.Zero;
        }
    }
}
