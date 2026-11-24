using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Mass model v1: each part's dry mass is a solid cylinder (its bounding cylinder, axis = part +Z) centred on the
    /// part's centre of mass. Its resources are settled aft (thrust is along +Z): a solid cylinder of the part's radius
    /// filling the aft fraction f = amount / capacity of the part's length L — centroid at z = −L/2 + fL/2 from the part
    /// origin, I_transverse = m(3r² + (fL)²)/12, I_axial = m r²/2. Inertia is summed about the vehicle's centre of mass
    /// by the parallel-axis theorem, in the vehicle frame. <see cref="PartMass"/> gives the same model part by part.
    /// </summary>
    /// <remarks>
    /// Reads (<see cref="Get"/>, <see cref="AsBuilt"/>) never write the vehicle: a stale record is computed past, not refilled. Only
    /// <see cref="Record"/> (the step) writes it. The computed value is a pure function of the parts, so a read's figure is bit-identical to
    /// what a record would store.
    /// </remarks>
    public sealed class MassPropertiesCalculator : IMassPropertiesRecorder, IPartMassDistribution
    {
        readonly IPartCatalog _parts;

        public MassPropertiesCalculator(IPartCatalog parts)
        {
            _parts = parts;
        }

        public MassProperties Get(VehicleState vehicle)
        {
            MassPropertiesCache cache = vehicle.MassCache;
            return cache.Valid ? cache.Value : Compute(vehicle);
        }

        public MassProperties AsBuilt(VehicleState vehicle) => vehicle.MassCache.HasValue ? vehicle.MassCache.Value : Compute(vehicle);

        public MassProperties Record(VehicleState vehicle)
        {
            MassPropertiesCache cache = vehicle.MassCache;
            if (!cache.Valid)
            {
                cache.Value = Compute(vehicle);
                cache.Valid = true;
                cache.HasValue = true;
            }

            return cache.Value;
        }

        public PartMass PartMass(VehicleState vehicle, int partIndex)
        {
            PartState part = vehicle.Parts[partIndex];
            PartDefinition definition = _parts.Get(part.DefinitionId);
            double dry = definition.DryMass;
            double resource = Resources(part, definition, out double fill);
            double mass = dry + resource;
            Vector3d dryCentre = PartCentreOfMass(part, definition);
            Vector3d resourceCentre = PropellantCentre(part, definition, fill);
            Vector3d centre = (dryCentre * dry + resourceCentre * resource) / mass;

            double r2 = definition.Radius * definition.Radius;
            Matrix3d inertia = Cylinder(dry, r2, definition.Length, part.Rotation) + Matrix3d.ParallelAxis(dry, dryCentre - centre);
            if (resource > 0)
            {
                inertia = inertia + Cylinder(resource, r2, fill * definition.Length, part.Rotation) + Matrix3d.ParallelAxis(resource, resourceCentre - centre);
            }

            return new PartMass(mass, centre, inertia);
        }

        MassProperties Compute(VehicleState vehicle)
        {
            double total = 0;
            Vector3d moment = Vector3d.Zero;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                double resource = Resources(part, definition, out double fill);
                total += definition.DryMass + resource;
                moment += PartCentreOfMass(part, definition) * definition.DryMass + PropellantCentre(part, definition, fill) * resource;
            }

            Vector3d com = moment / total;
            Matrix3d inertia = Matrix3d.Zero;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                double r2 = definition.Radius * definition.Radius;
                double dry = definition.DryMass;
                inertia = inertia + Cylinder(dry, r2, definition.Length, part.Rotation)
                                  + Matrix3d.ParallelAxis(dry, PartCentreOfMass(part, definition) - com);

                double resource = Resources(part, definition, out double fill);
                if (resource > 0)
                {
                    inertia = inertia + Cylinder(resource, r2, fill * definition.Length, part.Rotation)
                                      + Matrix3d.ParallelAxis(resource, PropellantCentre(part, definition, fill) - com);
                }
            }

            return new MassProperties(total, com, inertia);
        }

        /// <summary>A solid cylinder's inertia about its own centre (axis = part +Z), in the vehicle frame.</summary>
        static Matrix3d Cylinder(double mass, double radiusSquared, double length, QuaternionD rotation)
        {
            double axial = 0.5 * mass * radiusSquared;
            double transverse = mass * (3 * radiusSquared + length * length) / 12.0;
            return Matrix3d.Diagonal(transverse, transverse, axial).Rotated(rotation);
        }

        /// <summary>The settled propellant's centroid: the middle of the aft fraction <paramref name="fill"/> of the part, vehicle frame.</summary>
        static Vector3d PropellantCentre(PartState part, PartDefinition definition, double fill) =>
            part.Position + part.Rotation.Rotate(new Vector3d(0, 0, 0.5 * definition.Length * (fill - 1.0)));

        static Vector3d PartCentreOfMass(PartState part, PartDefinition definition) =>
            part.Position + part.Rotation.Rotate(definition.CentreOfMassOffset);

        /// <summary>The part's resource mass, kg, and the fraction of its tank capacity it fills (0 with no tanks).</summary>
        static double Resources(PartState part, PartDefinition definition, out double fill)
        {
            double amount = 0, capacity = 0;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is TankModuleState tank && definition.Modules[m] is TankModuleDefinition tankDefinition)
                {
                    amount += tank.Amount;
                    capacity += tankDefinition.Capacity;
                }
            }

            fill = capacity > 0 ? MathD.Clamp01(amount / capacity) : 0;
            return amount;
        }
    }
}
