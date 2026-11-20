namespace Spatium.Core.Vehicles
{
    /// <summary>Section-wide tank access, allocation-free (index-order loops over the part list).</summary>
    public sealed class PropellantSource : IPropellantSource
    {
        readonly IPartCatalog _parts;
        readonly IVehicleTopology _topology;

        public PropellantSource(IPartCatalog parts, IVehicleTopology topology)
        {
            _parts = parts;
            _topology = topology;
        }

        public double Available(VehicleState vehicle, int section, ResourceId resource)
        {
            int[] sections = _topology.Get(vehicle).Section;
            double sum = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (sections[i] == section)
                {
                    sum += InPart(vehicle.Parts[i], resource);
                }
            }

            return sum;
        }

        public double Draw(VehicleState vehicle, int section, ResourceId resource, double amount)
        {
            double available = Available(vehicle, section, resource);
            if (amount <= 0 || available <= 0)
            {
                return 0;
            }

            double drawn = System.Math.Min(amount, available);
            double fraction = drawn / available;
            bool emptying = drawn >= available;
            int[] sections = _topology.Get(vehicle).Section;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (sections[i] != section)
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is TankModuleDefinition tankDefinition && tankDefinition.Resource == resource
                        && part.Modules[m] is TankModuleState tank)
                    {
                        tank.Amount = emptying ? 0 : System.Math.Max(0, tank.Amount - tank.Amount * fraction);
                    }
                }
            }

            vehicle.InvalidateMass();
            return drawn;
        }

        double InPart(PartState part, ResourceId resource)
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            double sum = 0;
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is TankModuleDefinition tankDefinition && tankDefinition.Resource == resource
                    && part.Modules[m] is TankModuleState tank)
                {
                    sum += tank.Amount;
                }
            }

            return sum;
        }
    }
}
