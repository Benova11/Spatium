using Spatium.Core.Flight;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>Where an ascent stands after a step: still flying, in its orbit with the engines stopped, or over without it.</summary>
    public enum AscentVerdict
    {
        Flying = 0,
        ReachedOrbit = 1,
        Ended = 2,
    }

    /// <summary>
    /// The one rule for when an ascent is over (S8 T6: the headless runner and the watched flight in the scene ask the same question):
    /// reached, when the program has completed and let go and the guidance agrees the orbit is the target's; ended, when the program
    /// gave any other verdict or the vehicle is destroyed.
    /// </summary>
    public static class AscentEnd
    {
        public static AscentVerdict Of(IVehicleReader vehicle, IAscentGuidance guidance, AscentParameters program)
        {
            IFlightProgramReader state = vehicle.Program;
            if (!state.Engaged && state.Outcome == ProgramOutcome.Completed && guidance.IsComplete(vehicle, program))
            {
                return AscentVerdict.ReachedOrbit;
            }

            return state.Outcome != ProgramOutcome.None || vehicle.Situation == Situation.Destroyed ? AscentVerdict.Ended : AscentVerdict.Flying;
        }

        /// <summary>The Δv left on the stages the ascent may still fire (up to the payload marker), m/s.</summary>
        public static double Residual(IStageStack stages, VehicleId vehicle, int ascentStageLimit, ref StageSummary[] buffer)
        {
            int count = StageBuffer.Fill(stages, vehicle, ref buffer);
            double sum = 0;
            for (int k = 0; k < count; k++)
            {
                StageSummary stage = buffer[k];
                if ((stage.Burning || stage.Activation <= ascentStageLimit) && stage.CanFire && stage.Thrust > 0)
                {
                    sum += stage.DeltaV;
                }
            }

            return sum;
        }
    }

    /// <summary>
    /// A flight's propulsion lost (<see cref="PropulsionLossPlan"/>), applied between steps: every engine running on the vehicle is shut
    /// down as a flame-out stops it. One home for the headless runner and the watched flight.
    /// </summary>
    public static class PropulsionLoss
    {
        /// <summary>Shuts down every running engine of <paramref name="vehicle"/>; the number shut down.</summary>
        public static int Apply(IEngineShutdown shutdown, VehicleState vehicle, double time)
        {
            int lost = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (shutdown.ShutDown(vehicle, vehicle.Parts[i].InstanceId, time))
                {
                    lost++;
                }
            }

            return lost;
        }
    }

    /// <summary>
    /// A vehicle as one day flies it (S8 T6: how a company flight's variation reaches the simulation): the same blueprint over a
    /// catalogue in which every engine's specific impulse — in vacuum and at sea level — is scaled by one factor, its thrust kept, so
    /// the engines burn a little more or less propellant for the same push. 1 is the vehicle as drawn.
    /// </summary>
    public static class EngineDay
    {
        public static FlightVehicle With(FlightVehicle vehicle, double specificImpulseFactor)
        {
            if (!(specificImpulseFactor > 0)) throw new System.ArgumentOutOfRangeException(nameof(specificImpulseFactor));
            if (specificImpulseFactor == 1.0)
            {
                return vehicle;
            }

            var parts = new System.Collections.Generic.List<PartDefinition>(vehicle.Parts.Parts.Count);
            foreach (PartDefinition part in vehicle.Parts.Parts)
            {
                parts.Add(Varied(part, specificImpulseFactor));
            }

            return new FlightVehicle(new PartCatalog(parts), vehicle.Blueprint);
        }

        static PartDefinition Varied(PartDefinition part, double factor)
        {
            IPartModuleDefinition[] modules = null;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is EngineModuleDefinition engine)
                {
                    if (modules == null)
                    {
                        modules = new IPartModuleDefinition[part.Modules.Count];
                        for (int k = 0; k < modules.Length; k++)
                        {
                            modules[k] = part.Modules[k];
                        }
                    }

                    modules[m] = new EngineModuleDefinition(engine.VacuumThrust, engine.VacuumIsp * factor, engine.SeaLevelIsp * factor, engine.MinThrottle,
                        engine.Propellants, engine.GimbalRange, engine.Restarts, engine.SpoolTime);
                }
            }

            return modules == null ? part
                : new PartDefinition(part.Id, part.Name, part.DryMass, part.Radius, part.Length, part.CentreOfMassOffset, part.AttachNodes, modules, part.Aero,
                    part.Structure, part.Thermal);
        }
    }
}
