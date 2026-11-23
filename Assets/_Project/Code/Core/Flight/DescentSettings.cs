using System;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The DESCENT program's tunables (one home per number; the engine side maps them from <c>FlightControlSettings</c>; SI,
    /// angles in rad). Sources: flight-dynamics brief §D (gates, PDI rule, terminal law, guards), UX §6.2 (engage conditions),
    /// §7.5 (leg deploy, trim step, redesignation).
    /// </summary>
    public sealed class DescentSettings
    {
        public DescentSettings(
            DescentGate highGate,
            DescentGate lowGate,
            double engagePeriapsisAltitude,
            double engageAltitude,
            double minimumThrustToWeight,
            double deltaVMargin,
            double brakingThrottle,
            double gateArrivalTime,
            DescentTerminal terminal,
            DescentTimings timings,
            BrakingGuidanceSettings braking,
            double redesignationRange,
            double redesignationFloor,
            double realTimeBelow,
            double minimumTimeToGo,
            double pdiBracketArc,
            double landingBoomFromSun = 0.5 * System.Math.PI)
        {
            HighGate = highGate ?? throw new ArgumentNullException(nameof(highGate));
            LowGate = lowGate ?? throw new ArgumentNullException(nameof(lowGate));
            Terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
            Timings = timings ?? throw new ArgumentNullException(nameof(timings));
            Braking = braking ?? throw new ArgumentNullException(nameof(braking));
            if (!(engagePeriapsisAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(engagePeriapsisAltitude));
            if (!(engageAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(engageAltitude));
            if (!(minimumThrustToWeight > 1)) throw new ArgumentOutOfRangeException(nameof(minimumThrustToWeight));
            if (!(deltaVMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(deltaVMargin));
            if (!(brakingThrottle > 0) || brakingThrottle > 1) throw new ArgumentOutOfRangeException(nameof(brakingThrottle));
            if (!(gateArrivalTime > 0)) throw new ArgumentOutOfRangeException(nameof(gateArrivalTime));
            if (!(redesignationRange >= 0)) throw new ArgumentOutOfRangeException(nameof(redesignationRange));
            if (!(redesignationFloor >= 0)) throw new ArgumentOutOfRangeException(nameof(redesignationFloor));
            if (!(realTimeBelow >= 0)) throw new ArgumentOutOfRangeException(nameof(realTimeBelow));
            if (!(minimumTimeToGo > 0)) throw new ArgumentOutOfRangeException(nameof(minimumTimeToGo));
            if (!(pdiBracketArc > 0)) throw new ArgumentOutOfRangeException(nameof(pdiBracketArc));
            EngagePeriapsisAltitude = engagePeriapsisAltitude;
            EngageAltitude = engageAltitude;
            MinimumThrustToWeight = minimumThrustToWeight;
            DeltaVMargin = deltaVMargin;
            BrakingThrottle = brakingThrottle;
            GateArrivalTime = gateArrivalTime;
            RedesignationRange = redesignationRange;
            RedesignationFloor = redesignationFloor;
            RealTimeBelow = realTimeBelow;
            MinimumTimeToGo = minimumTimeToGo;
            PdiBracketArc = pdiBracketArc;
            if (!(landingBoomFromSun >= 0) || landingBoomFromSun > System.Math.PI) throw new ArgumentOutOfRangeException(nameof(landingBoomFromSun));
            LandingBoomFromSun = landingBoomFromSun;
        }

        /// <summary>
        /// The design values (brief §D Rec., Apollo-like (U)): high gate 2,000 m up, 4 km before the site at 50 m/s level and
        /// −30 m/s vertical; low gate 60 m up, 30 m before it at 2 and −2 m/s; engage with periapsis below 30 km or below 15 km
        /// (UX §6.2), local T/W ≥ 1.3 at full throttle, Δv ≥ the free-fall speed at the datum + 15 %; braking at 0.90 throttle (Apollo's
        /// 10 % margin) by <see cref="BrakingGuidanceSettings.Default"/>; next gate when the time-to-go is under 2 s; the terminal law and timings in their records; redesignation
        /// ±1 km above 500 m (brief §D APPROACH); real time below 500 m radar altitude; t_go never under 1 s (brief §D); a PDI
        /// bracket counts with the predicted cut-off within 1 rad of the gate.
        /// </summary>
        public static DescentSettings Default => new DescentSettings(
            new DescentGate(2000.0, 4000.0, 50.0, -30.0, 45.0 * MathD.DegreesToRadians),
            new DescentGate(60.0, 30.0, 2.0, -2.0, 45.0 * MathD.DegreesToRadians),
            30_000.0, 15_000.0, 1.3, 0.15, 0.90, 2.0, DescentTerminal.Default, DescentTimings.Default, BrakingGuidanceSettings.Default, 1000.0, 500.0, 500.0,
            1.0, 1.0);

        /// <summary>BRAKING's target: the high gate (its tilt limit is not applied in braking).</summary>
        public DescentGate HighGate { get; }

        /// <summary>APPROACH's target: the low gate, with APPROACH's tilt limit.</summary>
        public DescentGate LowGate { get; }

        /// <summary>DESCENT engages with the periapsis below this above the datum, m …</summary>
        public double EngagePeriapsisAltitude { get; }

        /// <summary>… or with the vehicle already below this above the datum, m.</summary>
        public double EngageAltitude { get; }

        /// <summary>Local T/W at full throttle at least this (UX §6.2).</summary>
        public double MinimumThrustToWeight { get; }

        /// <summary>Δv needed = the free-fall surface speed at the datum × (1 + this): the ideal plus the guidance's and hover's share.</summary>
        public double DeltaVMargin { get; }

        /// <summary>BRAKING's nominal throttle: PDI is timed so that braking at it meets the gate; the trim moves it from there (brief §D, Apollo's 10 % margin).</summary>
        public double BrakingThrottle { get; }

        /// <summary>A gate counts as reached when the time-to-go to it is under this, s (the law is singular at 0).</summary>
        public double GateArrivalTime { get; }

        /// <summary>TERMINAL's law.</summary>
        public DescentTerminal Terminal { get; }

        /// <summary>The program's timings (legs, guards, PDI prediction).</summary>
        public DescentTimings Timings { get; }

        /// <summary>BRAKING's guidance (<see cref="BrakingGuidance"/>).</summary>
        public BrakingGuidanceSettings Braking { get; }

        /// <summary>Redesignation moves the site at most this far (downrange and crossrange), m …</summary>
        public double RedesignationRange { get; }

        /// <summary>… and only above this radar altitude, m.</summary>
        public double RedesignationFloor { get; }

        /// <summary>Below this radar altitude a flying DESCENT holds warp at ×1 (<see cref="DescentWarpCeiling"/>), m.</summary>
        public double RealTimeBelow { get; }

        /// <summary>APPROACH's time-to-go never falls under this (brief §D: t_go ≥ 1 s; the law is singular at 0), s.</summary>
        public double MinimumTimeToGo { get; }

        /// <summary>
        /// The PDI scan takes a bracket only with the predicted cut-off within this arc of the gate (angle at the body's centre), rad:
        /// a sign change of the miss across the far side of the body is not a PDI.
        /// </summary>
        public double PdiBracketArc { get; }

        /// <summary>
        /// The landing azimuth DESCENT holds (S6 T11): the vehicle's +X (the stock wings' booms) this far in azimuth from the Sun, rad. The
        /// default, 90°, lays the booms square to the Sun — on the ground the one-axis wings then see it face-on (sin ψ = 1, M6 brief §4), the
        /// best surface power; 0 lays them along it (the worst, sin ψ = sin e).
        /// </summary>
        public double LandingBoomFromSun { get; }
    }
}
