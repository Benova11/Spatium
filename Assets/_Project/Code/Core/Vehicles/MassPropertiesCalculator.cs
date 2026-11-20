using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Mass model v0: each part's dry mass is a solid cylinder (its bounding cylinder, axis = part +Z) centred on the
    /// part's centre of mass; each part's resources are a point mass at that same centre of mass. Inertia is summed
    /// about the vehicle's centre of mass by the parallel-axis theorem, in the vehicle frame.
    /// </summary>
    public sealed class MassPropertiesCalculator : IMassProperties
    {
        readonly IPartCatalog _parts;

        public MassPropertiesCalculator(IPartCatalog parts)
        {
            _parts = parts;
        }

        public MassProperties Get(VehicleState vehicle)
        {
            MassPropertiesCache cache = vehicle.MassCache;
            if (!cache.Valid)
            {
                cache.Value = Compute(vehicle);
                cache.Valid = true;
            }

            return cache.Value;
        }

        MassProperties Compute(VehicleState vehicle)
        {
            double total = 0;
            Vector3d moment = Vector3d.Zero;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                double m = definition.DryMass + ResourceMass(part);
                total += m;
                moment += PartCentreOfMass(part, definition) * m;
            }

            Vector3d com = moment / total;
            Matrix3d inertia = Matrix3d.Zero;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                double dry = definition.DryMass;
                double r2 = definition.Radius * definition.Radius;
                double l2 = definition.Length * definition.Length;
                double axial = 0.5 * dry * r2;
                double transverse = dry * (3 * r2 + l2) / 12.0;
                Matrix3d own = Matrix3d.Diagonal(transverse, transverse, axial).Rotated(part.Rotation);
                double m = dry + ResourceMass(part);
                inertia = inertia + own + Matrix3d.ParallelAxis(m, PartCentreOfMass(part, definition) - com);
            }

            return new MassProperties(total, com, inertia);
        }

        static Vector3d PartCentreOfMass(PartState part, PartDefinition definition) =>
            part.Position + part.Rotation.Rotate(definition.CentreOfMassOffset);

        static double ResourceMass(PartState part)
        {
            double sum = 0;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is TankModuleState tank)
                {
                    sum += tank.Amount;
                }
            }

            return sum;
        }
    }
}
