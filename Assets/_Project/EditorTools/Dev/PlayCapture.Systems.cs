using System;
using System.Text;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Mission;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The living vehicle in the scripted missions (S6 T6): the crew's procedure as the player flies it — <c>Alt+U</c> / <c>Alt+H</c> through
    /// <see cref="ISystemsControls"/> (the keys' own actions), the SUN hold from the hold row — and the per-leg systems log set beside the LongRun's
    /// table: state of charge min/max, consumables, RCS per host, link coverage. A nominal run fails fast and legibly if the bus dies.
    /// </summary>
    static partial class PlayCapture
    {
        static double s_legSocMin = double.NaN, s_legSocMax = double.NaN;

        /// <summary>False in the failure scenarios: a dead bus is their point, not a regression.</summary>
        static bool s_busMustLive = true;

        static ISystemsControls SystemsControls(Context c) => c.Container.Resolve<ISystemsControls>();

        /// <summary>Wings (and antenna) out if stowed, then the SUN hold — the coast procedure (brief §8).</summary>
        static void DeployForCoast(Context c, bool wings = true)
        {
            Appendages(c, wings ? DeployTarget.Deployed : (DeployTarget?)null, DeployTarget.Deployed);
            c.Flight.SetHoldMode(AttitudeMode.Sun);
        }

        /// <summary>Wings and antenna stowed (before a burn over their load limit, PDI, the lunar ascent).</summary>
        static void StowAll(Context c) => Appendages(c, DeployTarget.Stowed, DeployTarget.Stowed);

        /// <summary>Wings and antenna out where the vehicle stands (on the surface: no hold).</summary>
        static void DeployAll(Context c) => Appendages(c, DeployTarget.Deployed, DeployTarget.Deployed);

        static void Appendages(Context c, DeployTarget? wings, DeployTarget? antenna)
        {
            if (!c.Container.Resolve<IAppendageReadouts>().TryGet(c.Universe.ActiveVehicleId, out AppendageReadout now))
            {
                return;
            }

            ISystemsControls controls = SystemsControls(c);
            if (wings.HasValue && now.Wings.Count > 0 && now.Wings.Target != wings.Value)
            {
                controls.ToggleWings();
            }

            if (antenna.HasValue && now.Antenna.Count > 0 && now.Antenna.Target != antenna.Value)
            {
                controls.ToggleAntenna();
            }

            Debug.Log($"PlayCapture: systems {SystemsMet(c)} wings {(wings.HasValue ? wings.Value.ToString() : "-")} HGA {(antenna.HasValue ? antenna.Value.ToString() : "-")}" +
                      $" (were {now.Wings.Target} {now.Wings.Deployed}/{now.Wings.Count}, HGA {now.Antenna.Target}); {SystemsState(c)}");
        }

        /// <summary>Each frame of a mission: the leg's state-of-charge range; a nominal run stops at once on a dead bus, naming the state.</summary>
        static void SystemsSample(Context c)
        {
            if (!c.Container.Resolve<IPowerReadouts>().TryGet(c.Universe.ActiveVehicleId, out PowerReadout power))
            {
                return;
            }

            if (!power.Ground)
            {
                s_legSocMin = double.IsNaN(s_legSocMin) ? power.StateOfCharge : Math.Min(s_legSocMin, power.StateOfCharge);
                s_legSocMax = double.IsNaN(s_legSocMax) ? power.StateOfCharge : Math.Max(s_legSocMax, power.StateOfCharge);
            }

            if (s_busMustLive && !power.BusUp)
            {
                throw new InvalidOperationException($"PlayCapture: the bus died at {SystemsMet(c)} (cause {power.DeadCause}) on a nominal run; {SystemsState(c)}");
            }
        }

        /// <summary>
        /// One <c>PlayCapture: systems leg</c> line, then a fresh range for the next leg. It carries the leg's end as simulation time (round-trip
        /// digits), step count and the universe's state hash — the LongRun's (Core's <see cref="Spatium.Core.Simulation.IStateHasher"/> over the universe state): two
        /// runs of a scripted mission reproduce when every leg's hash agrees (S6 T11).
        /// </summary>
        static void SystemsLeg(Context c, string leg)
        {
            var universe = c.Container.Resolve<Spatium.Core.Simulation.UniverseState>();
            Debug.Log($"PlayCapture: systems leg {leg}: t={universe.Time.ToString("R", Inv)} step {universe.StepCount} hash " +
                      $"{c.Container.Resolve<Spatium.Core.Simulation.IStateHasher>().Hash(universe):X16}; SoC min {s_legSocMin:P1} max {s_legSocMax:P1}; {SystemsState(c)}");
            s_legSocMin = s_legSocMax = double.NaN;
        }

        /// <summary>The systems now: SoC, bus, generation and load, wings; consumables; RCS per host; comms; coverage.</summary>
        static string SystemsState(Context c)
        {
            var text = new StringBuilder(256);
            var model = c.Container.Resolve<ISystemsReadModel>();
            if (c.Container.Resolve<IPowerReadouts>().TryGet(c.Universe.ActiveVehicleId, out PowerReadout p))
            {
                text.Append($"SoC {p.StateOfCharge:P1} bus {(p.BusUp ? "up" : "DEAD")} gen {p.Generation:F0} W load {p.Load:F0} W" +
                            $"{(p.InShadow ? " shadow" : " sun")} empty in {p.EmptyIn / 3600:F2} h edge-on {p.WingsEdgeOn}");
            }

            if (c.Container.Resolve<ILifeSupportReadouts>().TryGet(c.Universe.ActiveVehicleId, out LifeSupportReadout life))
            {
                text.Append($"; CO2 {life.CarbonDioxidePressure / 1000:F2} kPa O2 {life.OxygenPressure / 1000:F1} kPa {life.Condition}");
                for (int i = 0; life.Pools != null && i < life.Pools.Count; i++)
                {
                    text.Append($" {life.Pools[i].Resource.Value} {life.Pools[i].Total:F1}");
                }
            }

            if (c.Container.Resolve<IAttitudePropellantReadouts>().TryGet(c.Universe.ActiveVehicleId, out AttitudePropellantReadout rcs))
            {
                text.Append($"; RCS DB {(rcs.Automatic ? "AUTO " : "")}{rcs.DeadBand * 180 / Math.PI:F1} rate {rcs.HoldRate * 86400:F1} kg/d");
                for (int i = 0; i < rcs.Hosts.Count; i++)
                {
                    text.Append($" {model.HostLabel(i)} {rcs.Hosts[i].Amount:F1}{(rcs.Hosts[i].Sealed ? " sealed" : "")}");
                }
            }

            if (model.HasComms)
            {
                text.Append($"; link {model.Comms.Link.Tier} {model.Comms.Link.Station}");
            }

            MissionRecord record = c.Container.Resolve<IMissionRecordReader>().Record;
            text.Append($"; coverage {record.Systems.Coverage:P1}");
            return text.ToString();
        }

        static string SystemsMet(Context c) => MissionMet(c.Universe.Time);
    }
}
