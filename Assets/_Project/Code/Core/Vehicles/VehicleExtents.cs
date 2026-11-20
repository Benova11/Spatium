using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Extents from each part's bounding cylinder (origin at the part origin, axis along the part's +Z). The lowest point
    /// of a cylinder of radius R and length L along a unit direction u is on an end rim:
    /// c·u − (L/2)|a·u| − R√(1 − (a·u)²), with c the centre and a the axis.
    /// </summary>
    public sealed class VehicleExtents : IVehicleExtents
    {
        readonly IPartCatalog _parts;

        public VehicleExtents(IPartCatalog parts)
        {
            _parts = parts;
        }

        public double LowestPoint(IReadOnlyList<IPartReader> parts, Vector3d up)
        {
            double lowest = double.PositiveInfinity;
            for (int i = 0; i < parts.Count; i++)
            {
                IPartReader part = parts[i];
                lowest = System.Math.Min(lowest, Lowest(_parts.Get(part.DefinitionId), part.Position, part.Rotation, up));
            }

            return lowest;
        }

        public double LowestPoint(IPartReader part, Vector3d up) => Lowest(_parts.Get(part.DefinitionId), part.Position, part.Rotation, up);

        public double LowestPoint(VehicleBlueprint blueprint, Vector3d up)
        {
            double lowest = double.PositiveInfinity;
            for (int i = 0; i < blueprint.Parts.Count; i++)
            {
                lowest = System.Math.Min(lowest, LowestPoint(blueprint.Parts[i], up));
            }

            return lowest;
        }

        /// <summary>Points per end rim in <see cref="HullRim"/>: 8 (45° apart) keep a cylinder resting on an end supported all round.</summary>
        public const int RimPointsPerEnd = 8;

        public int HullRim(IPartReader part, Vector3d[] into)
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            QuaternionD rotation = part.Rotation;
            Vector3d axis = rotation.Rotate(Vector3d.UnitZ) * (0.5 * definition.Length);
            Vector3d x = rotation.Rotate(Vector3d.UnitX) * definition.Radius;
            Vector3d y = rotation.Rotate(Vector3d.UnitY) * definition.Radius;
            int count = 0;
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3d centre = part.Position + axis * end;
                for (int k = 0; k < RimPointsPerEnd; k++)
                {
                    double angle = 2.0 * System.Math.PI * k / RimPointsPerEnd;
                    into[count++] = centre + x * System.Math.Cos(angle) + y * System.Math.Sin(angle);
                }
            }

            return count;
        }

        public double LowestPoint(PartPlacement part, Vector3d up) => Lowest(_parts.Get(part.PartId), part.Position, part.Rotation, up);

        static double Lowest(PartDefinition definition, Vector3d position, QuaternionD rotation, Vector3d up)
        {
            double along = Vector3d.Dot(rotation.Rotate(Vector3d.UnitZ), up);
            double across = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - along * along));
            return Vector3d.Dot(position, up) - 0.5 * definition.Length * System.Math.Abs(along) - definition.Radius * across;
        }
    }
}
