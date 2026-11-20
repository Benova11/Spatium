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

        public double LowestPoint(PartPlacement part, Vector3d up) => Lowest(_parts.Get(part.PartId), part.Position, part.Rotation, up);

        static double Lowest(PartDefinition definition, Vector3d position, QuaternionD rotation, Vector3d up)
        {
            double along = Vector3d.Dot(rotation.Rotate(Vector3d.UnitZ), up);
            double across = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - along * along));
            return Vector3d.Dot(position, up) - 0.5 * definition.Length * System.Math.Abs(along) - definition.Radius * across;
        }
    }
}
