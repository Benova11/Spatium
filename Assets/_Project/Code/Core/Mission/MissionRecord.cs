using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Mission
{
    /// <summary>What a mission milestone is (UX §10.4, §17 "Mission record"), a stable id the summary words from its own table.</summary>
    public enum MissionEventKind
    {
        None = 0,

        /// <summary>Off the pad (Prelaunch → flying). Latitude/Longitude the pad.</summary>
        LiftOff = 1,

        /// <summary>The ascent program reached its orbit. Value1 periapsis, Value2 apoapsis above the datum (m).</summary>
        OrbitReached = 2,

        /// <summary>A burn ended. Leg its leg id; Value1 the Δv flown (m/s), Value2 the node's Δv when a node was flown (m/s, NaN by hand), Value3 its length (s).</summary>
        BurnCompleted = 3,

        /// <summary>The reference body changed. Body the new one.</summary>
        SphereChange = 4,

        /// <summary>
        /// Landed on an airless body. Value1 sink rate, Value2 horizontal speed (m/s), Value3 the distance from the target site (m, NaN without
        /// one); Latitude/Longitude where.
        /// </summary>
        Landing = 5,

        /// <summary>Lifted off from an airless body's surface. Value1 the time on the surface (s).</summary>
        SurfaceLiftOff = 6,

        /// <summary>Crossed the entry interface inbound. Value1 inertial speed (m/s), Value2 inertial γ (rad).</summary>
        EntryInterface = 7,

        /// <summary>The first parachute set (order 0) left its pack. Value1 altitude (m), Value2 air speed (m/s).</summary>
        Drogues = 8,

        /// <summary>The second parachute set (order 1) left its pack. Value1 altitude (m), Value2 air speed (m/s).</summary>
        Mains = 9,

        /// <summary>
        /// Down on a body with air (water or land). Value1 sink rate (m/s), Value2 peak sensed acceleration (m/s²), Value3 peak stagnation flux
        /// (W/m²); Surface the kind; Latitude/Longitude where.
        /// </summary>
        Splashdown = 10,

        /// <summary>The vehicle was destroyed.</summary>
        VehicleLost = 11,

        /// <summary>
        /// The crew was incapacitated (M6 brief §2; producer decision: the mission ends, crew lost). Value1 the cause
        /// (<c>Vehicles.CrewLossCause</c> as a number); the chain that led there is <see cref="MissionRecord.EndCauseChain"/>.
        /// </summary>
        CrewLost = 12,
    }

    /// <summary>One milestone with its time and numbers (meaning per <see cref="MissionEventKind"/>; SI, rad). Immutable; serializable.</summary>
    public readonly struct MissionEvent
    {
        public MissionEvent(MissionEventKind kind, double time, BodyId body, string leg, double value1, double value2, double value3, double latitude,
            double longitude, SurfaceKind surface)
        {
            Kind = kind;
            Time = time;
            Body = body;
            Leg = leg;
            Value1 = value1;
            Value2 = value2;
            Value3 = value3;
            Latitude = latitude;
            Longitude = longitude;
            Surface = surface;
        }

        public MissionEventKind Kind { get; }
        public double Time { get; }
        public BodyId Body { get; }
        public string Leg { get; }
        public double Value1 { get; }
        public double Value2 { get; }
        public double Value3 { get; }
        public double Latitude { get; }
        public double Longitude { get; }
        public SurfaceKind Surface { get; }

        public override string ToString() =>
            $"{Kind} {Body} {Leg} ({Value1:G6}, {Value2:G6}, {Value3:G6}) at {Latitude * MathD.RadiansToDegrees:F2}, {Longitude * MathD.RadiansToDegrees:F2} {Surface}";
    }

    /// <summary>A leg's totals (UX §10.4's PLANNED / USED; the budget is the mission target's, by <see cref="LegId"/>).</summary>
    public sealed class MissionLegTotal
    {
        /// <summary>For a save's reader (S6 gate-4 S4): a field the file lacks keeps this default.</summary>
        MissionLegTotal()
        {
        }

        public MissionLegTotal(string legId)
        {
            LegId = legId;
        }

        /// <summary>The leg (a <c>MissionLegDefinition.Id</c>: ascent, tli, mcc_out, loi, deorbit, descent, lunar_ascent, tei, mcc_return).</summary>
        public string LegId { get; }

        /// <summary>Δv of the nodes flown in the leg, m/s (0 when none) — each burn's own node, never another leg's (UX gate B9).</summary>
        public double Planned { get; set; }

        /// <summary>
        /// The programs' own predictions of the leg's burns, m/s (0 when none; UX gate B9 <c>est.</c>): a guided program's Δv flown so far
        /// plus its first converged velocity-to-go in that burn (ASCENT, lunar ASCENT, DESCENT's braking).
        /// </summary>
        public double Estimated { get; set; }

        /// <summary>Δv flown in the leg (sensed), m/s.</summary>
        public double Used { get; set; }

        /// <summary>Burns in the leg.</summary>
        public int Burns { get; set; }

        /// <summary>The stages whose engines burned in the leg, in order (<c>S9 DESCENT</c>).</summary>
        public List<string> Stages { get; set; } = new List<string>();
    }

    /// <summary>Where a lunar mission is (the leg rules' state, <see cref="IMissionLegRules"/>).</summary>
    public enum MissionProgress
    {
        Pad = 0,
        Ascent = 1,
        ParkingOrbit = 2,
        Outbound = 3,
        MoonOrbit = 4,
        MoonSurface = 5,
        MoonAscent = 6,
        Return = 7,
        Entry = 8,
        Ended = 9,
    }

    /// <summary>
    /// The mission record (UX §10.4 "Legs come from Core's mission record, not UI bookkeeping"; §17 <c>mission.*</c>): the milestones with
    /// their times and numbers and the Δv of each leg, of the active vehicle from its lift-off. Pure state on <c>UniverseState.Mission</c>
    /// (<b>saved</b>), kept by <see cref="MissionRecorderPhase"/>; the recorder's own memory (the burn in progress, the last situation and body)
    /// is here too, so a load resumes it.
    /// </summary>
    public sealed class MissionRecord
    {
        /// <summary>The vehicle recorded (the active vehicle at lift-off); none before.</summary>
        public VehicleId Vehicle { get; set; }

        /// <summary>The lift-off time, s (NaN before).</summary>
        public double LaunchTime { get; set; } = double.NaN;

        /// <summary>The end (splashdown, landing with air, or loss), s (NaN while flying).</summary>
        public double EndTime { get; set; } = double.NaN;

        public MissionProgress Progress { get; set; }

        public List<MissionEvent> Events { get; set; } = new List<MissionEvent>();

        public List<MissionLegTotal> Legs { get; set; } = new List<MissionLegTotal>();

        /// <summary>The vehicle's whole vacuum Δv at lift-off, m/s (NaN before; the summary's <c>of 20 097</c>).</summary>
        public double LaunchDeltaV { get; set; } = double.NaN;

        /// <summary>The vehicle's remaining vacuum Δv after its last burn, m/s (NaN before one; the summary's margin).</summary>
        public double DeltaVLeft { get; set; } = double.NaN;

        /// <summary>Crew seats aboard at lift-off (implied crew, ADR-0017).</summary>
        public int CrewSeats { get; set; }

        /// <summary>The Sun's elevation over the landing site at touchdown, rad (NaN without a landing).</summary>
        public double LandingSunElevation { get; set; } = double.NaN;

        /// <summary>
        /// The capsule's limit the splashdown or landing with air was judged against, m/s: on water the hard limit, on land the
        /// destruction limit (UX §10.3, S13: <c>within the 9 m/s capsule limit</c>); NaN when not recorded.
        /// </summary>
        public double SplashLimit { get; set; } = double.NaN;

        /// <summary>ENTRY's bank reversals in this flight (kept while ENTRY runs; its memory clears on release).</summary>
        public int EntryReversals { get; set; }

        // The recorder's memory.
        public Situation LastSituation { get; set; }
        public BodyId LastBody { get; set; }
        public double LandedAt { get; set; } = double.NaN;
        public bool Burning { get; set; }
        public double BurnStart { get; set; }
        public double LastThrust { get; set; }
        public Vector3d SensedLast { get; set; }
        public double BurnUsed { get; set; }
        public Flight.FlightProgramId BurnProgram { get; set; }
        public double BurnPlanned { get; set; } = double.NaN;
        public double BurnEstimate { get; set; } = double.NaN;
        public List<string> BurnStages { get; set; } = new List<string>();
        public int BurnStageMark { get; set; } = -1;
        public double LastRadius { get; set; } = double.NaN;
        public bool SeenOnPad { get; set; }
        public double BurnPeriapsisBefore { get; set; }
        public int ChuteSetsOut { get; set; }
        public bool Interfaced { get; set; }

        /// <summary>
        /// The vehicle-system facts of the recorded vehicle (saved; M6, UX living-vehicle §15): bus failures and restarts, supplies
        /// exhausted, CO₂ removal stopping, the crew lost, appendages torn off, RCS hosts emptied, and the telemetry gaps (LOS/AOS) —
        /// written by <c>VehicleSystems.VehicleSystemEventLog</c> at their exact times.
        /// </summary>
        public List<VehicleSystems.VehicleSystemEvent> SystemEvents { get; set; } = new List<VehicleSystems.VehicleSystemEvent>();

        /// <summary>
        /// The systems figures the summary shows (UX living-vehicle §10, §15 <c>mission.systems</c>; saved), kept by the recorder: the lowest state
        /// of charge and when, the state of charge at splashdown, the cabin CO₂ peak, the link coverage, and at the end the life-support amounts and
        /// the RCS used per host.
        /// </summary>
        public MissionSystemsRecord Systems { get; set; } = new MissionSystemsRecord();

        /// <summary>
        /// The end-cause chain (UX §6.4): the system facts that led to the ending, in time order — e.g. bus dead (cause: wings stowed) →
        /// CO₂ removal stopped → crew lost. Empty unless the crew was lost.
        /// </summary>
        public List<VehicleSystems.VehicleSystemEvent> EndCauseChain()
        {
            var chain = new List<VehicleSystems.VehicleSystemEvent>();
            if (!TryGetFirst(MissionEventKind.CrewLost, out _))
            {
                return chain;
            }

            for (int i = 0; i < SystemEvents.Count; i++)
            {
                switch (SystemEvents[i].Kind)
                {
                    case VehicleSystems.VehicleSystemEventKind.BusDead:
                    case VehicleSystems.VehicleSystemEventKind.CarbonDioxideRemovalStopped:
                    case VehicleSystems.VehicleSystemEventKind.OxygenSupplyExhausted:
                    case VehicleSystems.VehicleSystemEventKind.WaterExhausted:
                    case VehicleSystems.VehicleSystemEventKind.LithiumHydroxideExhausted:
                    case VehicleSystems.VehicleSystemEventKind.CrewLost:
                        chain.Add(SystemEvents[i]);
                        break;
                }
            }

            return chain;
        }

        /// <summary>The leg's totals (created on first use).</summary>
        public MissionLegTotal Leg(string legId)
        {
            for (int i = 0; i < Legs.Count; i++)
            {
                if (Legs[i].LegId == legId)
                {
                    return Legs[i];
                }
            }

            var leg = new MissionLegTotal(legId);
            Legs.Add(leg);
            return leg;
        }

        /// <summary>The leg's Δv flown so far (0 for a leg not flown), m/s.</summary>
        public double UsedOn(string legId)
        {
            for (int i = 0; i < Legs.Count; i++)
            {
                if (Legs[i].LegId == legId)
                {
                    return Legs[i].Used;
                }
            }

            return 0;
        }

        /// <summary>The first event of <paramref name="kind"/>; false when none.</summary>
        public bool TryGetFirst(MissionEventKind kind, out MissionEvent found)
        {
            for (int i = 0; i < Events.Count; i++)
            {
                if (Events[i].Kind == kind)
                {
                    found = Events[i];
                    return true;
                }
            }

            found = default;
            return false;
        }
    }
}
