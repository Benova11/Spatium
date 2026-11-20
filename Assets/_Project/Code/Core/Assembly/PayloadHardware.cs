using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IPayloadHardware"/>, by module: a <see cref="LandingLegModuleDefinition"/>, a
    /// <see cref="CommandModuleDefinition"/> with crew seats, a <see cref="HeatShieldModuleDefinition"/>. A new kind of payload
    /// hardware is a module here, in one place.
    /// </summary>
    public sealed class PayloadHardware : IPayloadHardware
    {
        readonly IPartCatalog _parts;

        public PayloadHardware(IPartCatalog parts)
        {
            _parts = parts;
        }

        public bool IsPayload(string partId)
        {
            if (!_parts.TryGet(partId, out PartDefinition definition))
            {
                return false;
            }

            for (int m = 0; m < definition.Modules.Count; m++)
            {
                IPartModuleDefinition module = definition.Modules[m];
                if (module is LandingLegModuleDefinition || module is HeatShieldModuleDefinition
                    || (module is CommandModuleDefinition command && command.CrewSeats > 0))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
