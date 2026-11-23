using System.Collections.Generic;
using Spatium.Core.Comms;
using Spatium.Core.Math;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The living vehicle on the reference mission (S6 T4; M6 brief §8 procedure): the wings and the high-gain antenna stowed from lift-off
    /// to TLI cut-off and deployed after it, stowed for PDI → touchdown, deployed on the surface, stowed for lunar ascent → TEI and for each
    /// return correction flown, the dead-bands AUTO, the return stage jettisoned at EI − 15 min. What the failure cases change is
    /// <see cref="Procedure"/>. Each frame the state of charge's range per leg, the link coverage and the system events are kept.
    /// </summary>
    public sealed partial class LunarMission
    {
        /// <summary>How the crew flies the systems (nominal by default; the failure cases change it before <see cref="Fly"/>).</summary>
        public SystemsProcedure Procedure { get; } = new SystemsProcedure();

        /// <summary>State of charge at splashdown and after the recovery wait (NaN until then).</summary>
        public double SplashStateOfCharge { get; private set; } = double.NaN;

        public double RecoveryStateOfCharge { get; private set; } = double.NaN;

        /// <summary>Life-support and RCS amounts kept at splashdown, kg (the brief §8 table).</summary>
        public Dictionary<string, double> AtSplashdown { get; } = new Dictionary<string, double>();

        /// <summary>RCS remaining per host when the return stage is jettisoned, kg.</summary>
        public Dictionary<string, double> AtJettison { get; } = new Dictionary<string, double>();

        /// <summary>The bus state of charge of the vehicle now (0..1; NaN without batteries).</summary>
        public double StateOfCharge
        {
            get
            {
                double energy = 0, capacity = 0;
                foreach (PartState part in Vehicle.Parts)
                {
                    var modules = Sim.Parts.Get(part.DefinitionId).Modules;
                    for (int m = 0; m < modules.Count; m++)
                    {
                        if (modules[m] is BatteryModuleDefinition battery && part.Modules[m] is BatteryModuleState state)
                        {
                            energy += state.Energy;
                            capacity += battery.Capacity;
                        }
                    }
                }

                return capacity > 0 ? energy / capacity : double.NaN;
            }
        }

        /// <summary>Deploys or stows the wings and the antenna (Alt+U / Alt+H) and gives Control a fixed step to act on it.</summary>
        public void Appendages(DeployCommand wings, DeployCommand antenna)
        {
            Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input);
            Sim.Inputs.Write(Vehicle.Id, input.WithAppendages(wings, antenna));
            Frames(2, 1);
            Sim.Inputs.TryRead(Vehicle.Id, out input);
            Sim.Inputs.Write(Vehicle.Id, input.WithAppendages(DeployCommand.None, DeployCommand.None));
            Log.AppendLine($"    {Elapsed(Sim.Universe.Time)} wings {wings}, HGA {antenna}: SoC {StateOfCharge:P1}");
        }

        /// <summary>Sets the hold's dead-band (Alt+B), rad (0: AUTO).</summary>
        public void DeadBand(double deadBand)
        {
            Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input);
            Sim.Inputs.Write(Vehicle.Id, input.WithDeadBand(deadBand));
            Frames(1, 1);
        }

        /// <summary>After TLI's cut-off and the third stage's disposal: out with the wings (unless the procedure forgets) and the antenna, then the coast hold.</summary>
        void DeployAfterTli()
        {
            Appendages(Procedure.WingsAfterTli ? DeployCommand.Deploy : DeployCommand.None, DeployCommand.Deploy);
            CoastHold();
        }

        void StowAll() => Appendages(DeployCommand.Stow, DeployCommand.Stow);

        /// <summary>Wings and antenna out where the vehicle stands (on the surface: no hold change).</summary>
        void DeployAll() => Appendages(DeployCommand.Deploy, DeployCommand.Deploy);

        /// <summary>Wings and antenna out for a coast, and the coast hold.</summary>
        void DeployForCoast()
        {
            DeployAll();
            CoastHold();
        }

        /// <summary>The procedure's coast hold (nominal: SUN — the booms square to the Sun), as the pilot selects it; true to chain legs.</summary>
        bool CoastHold()
        {
            Sim.Inputs.TryRead(Vehicle.Id, out ControlInput input);
            Sim.Inputs.Write(Vehicle.Id, input.Commanded(0, Procedure.CoastHold, Vector3d.Zero));
            return true;
        }

        /// <summary>The per-frame record: the current leg's state-of-charge range.</summary>
        void RecordSystems()
        {
            if (Legs.Count == 0)
            {
                return;
            }

            double soc = StateOfCharge;
            LunarMissionLeg leg = Legs[Legs.Count - 1];
            if (!double.IsNaN(soc))
            {
                leg.SocMin = double.IsNaN(leg.SocMin) ? soc : System.Math.Min(leg.SocMin, soc);
                leg.SocMax = double.IsNaN(leg.SocMax) ? soc : System.Math.Max(leg.SocMax, soc);
            }
        }

        /// <summary>The amounts the brief's table lists, kg, into <paramref name="into"/>.</summary>
        void Amounts(Dictionary<string, double> into)
        {
            if (into == AtJettison)
            {
                JettisonTime = Sim.Universe.Time;
            }

            into["O2"] = Sim.LifeSupport.Total(Vehicle, LifeSupportResources.Oxygen);
            into["water"] = Sim.LifeSupport.Total(Vehicle, LifeSupportResources.Water);
            into["food"] = Sim.LifeSupport.Total(Vehicle, LifeSupportResources.Food);
            into["LiOH"] = Sim.LifeSupport.Total(Vehicle, LifeSupportResources.LithiumHydroxide);
            into["RCS R"] = Rcs(TestLv9.Service3);
            into["RCS capsule"] = Rcs(TestLv9.Capsule1);
        }

        /// <summary>MMH + NTO in the part <paramref name="partId"/>, kg (NaN once it has left the vehicle).</summary>
        public double Rcs(int partId)
        {
            int index = Vehicle.IndexOfPart(partId);
            if (index < 0)
            {
                return double.NaN;
            }

            double total = 0;
            PartState part = Vehicle.Parts[index];
            var modules = Sim.Parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is TankModuleDefinition tank && (tank.Resource == TestSystems.Mmh || tank.Resource == TestSystems.Nto) && part.Modules[m] is TankModuleState state)
                {
                    total += state.Amount;
                }
            }

            return total;
        }

        /// <summary>The link coverage counted on the vehicle so far, 0..1.</summary>
        public double FlightCoverage => Vehicle.Systems.CountedTime > 0 ? Vehicle.Systems.LinkedTime / Vehicle.Systems.CountedTime : double.NaN;

        /// <summary>The system events of the mission's vehicle so far.</summary>
        public List<VehicleSystemEvent> SystemEvents(VehicleSystemEventKind kind) =>
            Sim.Events.Systems.FindAll(e => e.Kind == kind && e.Vehicle == Vehicle.Id);

        /// <summary>After splashdown: the state of charge there, then the 4 h recovery wait on the capsule's battery (brief §8).</summary>
        void Recover()
        {
            SplashTime = Sim.Universe.Time;
            SplashStateOfCharge = StateOfCharge;
            Amounts(AtSplashdown);
            WarpTo(Sim.Universe.Time + RecoveryWait);
            RecoveryStateOfCharge = StateOfCharge;
        }

        /// <summary>The power read-out a minute after the wings came out on the surface (the landed heading's balance; its "empty in" from the walk).</summary>
        public Spatium.Core.Power.PowerReadout SurfacePower;

        /// <summary>When the capsule came to rest on the water and when the return stage was jettisoned, s.</summary>
        public double SplashTime { get; private set; } = double.NaN;

        public double JettisonTime { get; private set; } = double.NaN;

        /// <summary>
        /// Coasts (attitude hold, no program) under the warp a player asks for until <paramref name="stop"/> holds or <paramref name="seconds"/> pass,
        /// pressing warp again after each stop Core makes (the failure cases' long coasts).
        /// </summary>
        public void CoastUntil(double seconds, System.Func<bool> stop)
        {
            Coast(0);
            WarpTo(Sim.Universe.Time + seconds, stop);
        }

        /// <summary>The recovery wait the brief's capsule margin is for, s (4 h).</summary>
        public const double RecoveryWait = 4 * 3600.0;
    }

    /// <summary>What the crew does with the systems (the nominal procedure, brief §8, unless a failure case says otherwise).</summary>
    public sealed class SystemsProcedure
    {
        /// <summary>Deploy the wings after TLI (failure case 1: false).</summary>
        public bool WingsAfterTli { get; set; } = true;

        /// <summary>The return stage's jettison before EI, s (nominal 15 min; failure case 2: earlier).</summary>
        public double JettisonLead { get; set; } = 900.0;

        /// <summary>The dead-band set on the return coast after TEI, rad (0: AUTO; failure case 3: 0.1°).</summary>
        public double ReturnDeadBand { get; set; }

        /// <summary>Stop the mission after TLI's disposal and coast (failure case 1).</summary>
        public bool StopAfterTli { get; set; }

        /// <summary>The hold flown on the coasts (nominal: SUN; the edge-on case holds its attitude with the Sun along the booms).</summary>
        public AttitudeMode CoastHold { get; set; } = AttitudeMode.Sun;
    }
}
