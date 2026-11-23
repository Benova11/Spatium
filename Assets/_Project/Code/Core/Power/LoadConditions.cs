using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Power
{
    /// <summary>
    /// The one table of what a <see cref="LoadCondition"/> and a <see cref="LoadPhase"/> mean (M6 brief §1 load table): the only switch
    /// on them. "Recovered" is down on a body with air (splashed, or landed there).
    /// </summary>
    public sealed class LoadConditions
    {
        readonly IPartCatalog _parts;
        readonly IBodyCatalog _bodies;

        public LoadConditions(IPartCatalog parts, IBodyCatalog bodies)
        {
            _parts = parts;
            _bodies = bodies;
        }

        /// <summary>True when the vehicle is down on a body with air (the recovery wait).</summary>
        public bool Recovered(VehicleState vehicle) =>
            vehicle.Situation == Situation.Splashed || (vehicle.Situation == Situation.Landed && _bodies.Get(vehicle.ReferenceBody).Atmosphere.HasAtmosphere);

        /// <summary>True when <paramref name="entry"/> on part <paramref name="partIndex"/> draws now.</summary>
        public bool Draws(in LoadEntry entry, VehicleState vehicle, int partIndex, double time, bool recovered)
        {
            if (entry.Phase == LoadPhase.Flight && recovered || entry.Phase == LoadPhase.Recovered && !recovered)
            {
                return false;
            }

            PartState part = vehicle.Parts[partIndex];
            switch (entry.Condition)
            {
                case LoadCondition.Always:
                    return true;
                case LoadCondition.Crewed:
                    return Crewed(part, time);
                case LoadCondition.Deployed:
                    return Deployed(part, time);
                case LoadCondition.Firing:
                    return Firing(part);
                case LoadCondition.Descent:
                    return vehicle.Program.Engaged && vehicle.Program.Active == FlightProgramId.Descent;
                case LoadCondition.Entry:
                    return InAir(vehicle);
                case LoadCondition.Surface:
                    return vehicle.Situation == Situation.Landed && !_bodies.Get(vehicle.ReferenceBody).Atmosphere.HasAtmosphere;
                default:
                    return false;
            }
        }

        bool InAir(VehicleState vehicle)
        {
            if (vehicle.Situation != Situation.Flying)
            {
                return false;
            }

            CelestialBodyDefinition body = _bodies.Get(vehicle.ReferenceBody);
            return body.Atmosphere.HasAtmosphere && vehicle.Position.Magnitude < body.Radius + body.Atmosphere.Height;
        }

        /// <summary>A living crew at <paramref name="time"/> (a crew lost at a segment's end still draws over that segment).</summary>
        static bool Crewed(PartState part, double time)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is CabinModuleState cabin)
                {
                    return cabin.Condition != CrewCondition.Lost || cabin.LostAt > time;
                }
            }

            return false;
        }

        bool Deployed(PartState part, double time)
        {
            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
            {
                if (modules[m] is IDeployableModule deployable && part.Modules[m] is DeployableModuleState state && !DeployableRule.IsStowed(deployable, state, time))
                {
                    return true;
                }
            }

            return false;
        }

        static bool Firing(PartState part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is EngineModuleState engine && engine.CurrentThrust > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
