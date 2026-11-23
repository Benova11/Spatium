using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// The reference <see cref="IContactGeometry"/>: legs from the landing-gear reader, rims from the vehicle's extents, hull limits from the
    /// parts' data.
    /// </summary>
    public sealed class ContactGeometry : IContactGeometry
    {
        /// <summary>Points per part in <see cref="ContactCandidate.Key"/>: the rim points, then the pad.</summary>
        const int PointsPerPart = 2 * VehicleExtents.RimPointsPerEnd + 1;
        const int PadIndex = PointsPerPart - 1;

        readonly ILandingGearReader _gear;
        readonly IVehicleExtents _extents;
        readonly IPartCatalog _parts;
        readonly Vector3d[] _rim = new Vector3d[2 * VehicleExtents.RimPointsPerEnd];

        public ContactGeometry(ILandingGearReader gear, IVehicleExtents extents, IPartCatalog parts)
        {
            _parts = parts;
            _gear = gear;
            _extents = extents;
        }

        public SurfaceContactLimits HullLimits(VehicleState vehicle, Terrain.SurfaceKind surface, SurfaceContactTable defaults)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartDefinition definition = _parts.Get(vehicle.Parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is HullImpactModuleDefinition hull)
                    {
                        return hull.Limits.For(surface);
                    }
                }
            }

            return defaults.For(surface);
        }

        static int Key(int partInstanceId, int index) => partInstanceId * PointsPerPart + index;

        public int Collect(VehicleState vehicle, double time, ref ContactCandidate[] into)
        {
            int needed = vehicle.Parts.Count * _rim.Length;
            if (into == null || into.Length < needed)
            {
                Array.Resize(ref into, System.Math.Max(needed, 16));
            }

            int count = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (_gear.TryGetLeg(part, out LandingLegModuleDefinition leg, out ILandingLegModuleReader state))
                {
                    if (_gear.IsDown(leg, state, time))
                    {
                        into[count++] = new ContactCandidate(i, part.InstanceId, Key(part.InstanceId, PadIndex), part.Position + part.Rotation.Rotate(leg.FootPosition), leg);
                    }

                    continue;
                }

                int rim = _extents.HullRim(part, _rim);
                for (int k = 0; k < rim; k++)
                {
                    into[count++] = new ContactCandidate(i, part.InstanceId, Key(part.InstanceId, k), _rim[k], null);
                }
            }

            return count;
        }
    }
}
