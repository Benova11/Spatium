namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The reference <see cref="ILandingGearReader"/> and <see cref="ILandingGearCommands"/>. Extension is linear in time:
    /// e(t) = clamp(e₀ ± (t − t₀)/T, 0, 1), + toward deployed, − toward stowed (T the leg's deploy time).
    /// </summary>
    public sealed class LandingGear : ILandingGearReader, ILandingGearCommands
    {
        readonly IPartCatalog _parts;

        public LandingGear(IPartCatalog parts)
        {
            _parts = parts;
        }

        public bool TryGetLeg(IPartReader part, out LandingLegModuleDefinition leg, out ILandingLegModuleReader state)
        {
            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
            {
                if (modules[m] is LandingLegModuleDefinition definition && part.Modules[m] is ILandingLegModuleReader reader)
                {
                    leg = definition;
                    state = reader;
                    return true;
                }
            }

            leg = null;
            state = null;
            return false;
        }

        public double Extension(LandingLegModuleDefinition leg, ILandingLegModuleReader state, double time)
        {
            double travel = System.Math.Max(0.0, time - state.ChangedAt) / leg.DeployTime;
            double extension = state.Target == GearTarget.Deployed ? state.Extension + travel : state.Extension - travel;
            return extension < 0 ? 0 : extension > 1 ? 1 : extension;
        }

        public bool IsDown(LandingLegModuleDefinition leg, ILandingLegModuleReader state, double time) => Extension(leg, state, time) >= 1.0;

        public void Deploy(VehicleState vehicle, double time) => Command(vehicle, GearTarget.Deployed, time);

        public void Stow(VehicleState vehicle, double time) => Command(vehicle, GearTarget.Stowed, time);

        void Command(VehicleState vehicle, GearTarget target, double time)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (!TryGetLeg(part, out LandingLegModuleDefinition leg, out ILandingLegModuleReader reader) || !(reader is LandingLegModuleState state))
                {
                    continue;
                }

                double now = Extension(leg, state, time);
                state.Extension = now;
                state.ChangedAt = time;
                state.Target = target;
            }
        }
    }
}
