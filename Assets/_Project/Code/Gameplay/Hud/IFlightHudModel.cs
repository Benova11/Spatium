using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>One row of the HUD's stage stack.</summary>
    public readonly struct HudStage
    {
        public HudStage(string label, double propellantFraction, double deltaV, double burnTime, bool current, int activation,
            EngineCondition engines, int restartsLeft)
        {
            Activation = activation;
            Engines = engines;
            RestartsLeft = restartsLeft;
            Label = label;
            PropellantFraction = propellantFraction;
            DeltaV = deltaV;
            BurnTime = burnTime;
            Current = current;
        }

        /// <summary>e.g. <c>S9 DESCENT</c>: the activation number and the stage's role (UX return-and-entry §6.3).</summary>
        public string Label { get; }

        /// <summary>0..1.</summary>
        public double PropellantFraction { get; }

        /// <summary>Vacuum Δv, m/s.</summary>
        public double DeltaV { get; }

        /// <summary>Burn time at full throttle, s.</summary>
        public double BurnTime { get; }

        /// <summary>The stage burning now, or the next to light when none is.</summary>
        public bool Current { get; }

        /// <summary>The activation that lights the stage's engines (S1 = 0).</summary>
        public int Activation { get; }

        /// <summary>
        /// The stage's engines, the worst of them: flamed out over shut down over running over not yet lit.
        /// </summary>
        public EngineCondition Engines { get; }

        /// <summary>Relights left (the fewest among the stage's engines); <see cref="EngineStatus.Unlimited"/> when unlimited.</summary>
        public int RestartsLeft { get; }
    }

    /// <summary>The attitude ball's inputs: angles, and unit directions in the vehicle frame (nose +Z, top +Y).</summary>
    public readonly struct HudAttitude
    {
        public HudAttitude(AttitudeAngles angles, Vector3d east, Vector3d north, Vector3d up, Vector3d prograde, Vector3d normal, Vector3d radial,
            bool directionsValid)
        {
            DirectionsValid = directionsValid;
            Angles = angles;
            East = east;
            North = north;
            Up = up;
            Prograde = prograde;
            Normal = normal;
            Radial = radial;
        }

        public AttitudeAngles Angles { get; }
        public Vector3d East { get; }
        public Vector3d North { get; }
        public Vector3d Up { get; }

        /// <summary>Prograde in the active speed frame (retrograde is its negative).</summary>
        public Vector3d Prograde { get; }

        /// <summary>Orbit normal in the active speed frame (anti-normal is its negative).</summary>
        public Vector3d Normal { get; }

        /// <summary>Radial out in the active speed frame (radial in is its negative).</summary>
        public Vector3d Radial { get; }

        /// <summary>False when the velocity in the active frame is too small to give a direction (e.g. on the pad in SRF).</summary>
        public bool DirectionsValid { get; }
    }

    /// <summary>
    /// The flight HUD's read model (UX spec §2.3): the one home of every value the HUD shows, in SI and radians,
    /// refreshed once per frame. NaN means "not applicable" (the UI shows —). Never formatted here.
    /// </summary>
    public interface IFlightHudModel
    {
        bool HasVehicle { get; }

        /// <summary>The active vehicle was destroyed: read-outs are NaN, the camera holds.</summary>
        bool VehicleLost { get; }

        string VehicleName { get; }

        /// <summary>Seconds since launch; NaN before launch (<c>T+ —</c>).</summary>
        double MissionElapsed { get; }

        /// <summary>Simulation time, s since J2000 (TT ≈ UTC for display).</summary>
        double SimTime { get; }

        double WarpRequested { get; }
        double WarpEffective { get; }

        /// <summary>The highest warp rate allowed now (Core's <c>IWarpLimits</c>).</summary>
        double WarpLimitMax { get; }

        /// <summary>Why warp is limited; <see cref="Core.Simulation.WarpLimitReason.None"/> when only the ladder's top limits.</summary>
        WarpLimitReason WarpLimitReason { get; }

        /// <summary>The body the limit names (whose atmosphere or surface); empty when none.</summary>
        string WarpLimitBody { get; }

        /// <summary>The limiting vehicle's altitude when it is the active one, m; NaN otherwise.</summary>
        double WarpLimitAltitude { get; }

        /// <summary>
        /// The name of another vehicle that holds warp down (debris falling through the air), empty when the limit is the active
        /// vehicle's own (review N4: the reason names whose it is).
        /// </summary>
        string WarpLimitVehicle { get; }

        /// <summary>The flight computer's ascent program is flying.</summary>
        bool AscentEngaged { get; }

        /// <summary>The ascent program finished on its own: the orbit is reached and it has disengaged itself.</summary>
        bool AscentCompleted { get; }

        /// <summary>The flight computer on the active vehicle (Core's <c>ProgramStatus</c>: program, state, phase, status line, outcome, report, refusal).</summary>
        ProgramStatus Program { get; }

        /// <summary>The program G would engage now (UX §6.1 default selection by context).</summary>
        FlightProgramId ProgramSelection { get; }

        bool Paused { get; }

        string ReferenceBodyName { get; }

        /// <summary>The altitude datum's label (Earth <c>ASL</c>, Moon <c>DATUM</c>).</summary>
        string DatumLabel { get; }

        /// <summary>The body's atmosphere top above the datum, m; 0 when airless.</summary>
        double AtmosphereHeight { get; }

        /// <summary>True when the orbit figures apply (in flight); false when landed, on the pad or lost.</summary>
        bool InFlight { get; }

        /// <summary>
        /// The one rule for when a low periapsis is news (spec §2.5): in flight, and not while climbing under thrust below
        /// the body's surface-frame ceiling (an underground periapsis is expected during ascent), not below an airless body's
        /// surface-frame ceiling (planning UX §7.3: the STOP warning speaks there), and not while the ascent
        /// program is engaged (it is flying to orbit). Alerts and the periapsis colour both follow it.
        /// </summary>
        bool TrajectoryAlertsArmed { get; }

        bool ClosedOrbit { get; }
        double ApoapsisAltitude { get; }
        double PeriapsisAltitude { get; }
        double TimeToApoapsis { get; }
        double TimeToPeriapsis { get; }

        /// <summary>The reference body's radius, m (the orbit sketches).</summary>
        double ReferenceRadius { get; }

        /// <summary>
        /// Review N5 (UX return-and-entry §6.1), the one rule for every view: an orbit dipping under the datum reads <c>Pe — (suborbital)</c>, one
        /// wholly under it <c>Ap —</c> too. The shown apsides and their times are NaN then.
        /// </summary>
        bool Suborbital { get; }

        bool Buried { get; }
        double ShownApoapsis { get; }
        double ShownTimeToApoapsis { get; }
        double ShownPeriapsis { get; }
        double ShownTimeToPeriapsis { get; }

        /// <summary>Inclination to the reference body's equator, rad.</summary>
        double Inclination { get; }

        double Period { get; }

        /// <summary>Seconds until the trajectory meets the surface; NaN when it does not.</summary>
        double TimeToImpact { get; }

        /// <summary>Altitude above the reference radius, m.</summary>
        double Altitude { get; }

        /// <summary>Height above terrain, m; NaN (no terrain model yet, or above the read-out ceiling).</summary>
        double TerrainAltitude { get; }

        double VerticalSpeed { get; }
        double SpeedSurface { get; }
        double SpeedOrbital { get; }

        SpeedFrame Frame { get; }

        /// <summary>The speed in <see cref="Frame"/>.</summary>
        double Speed { get; }

        /// <summary>True on the frame the speed frame switched (auto or manual).</summary>
        bool FrameChanged { get; }

        HudAttitude Attitude { get; }

        /// <summary>0..1.</summary>
        double ThrottleCommand { get; }

        /// <summary>Mean spooled throttle of the ignited engines, 0..1.</summary>
        double ThrottleActual { get; }

        /// <summary>
        /// Thrust over local weight on the reference body (<see cref="ReferenceBodyName"/> labels it); NaN beyond one body radius above
        /// its surface, where a weight there means nothing (UX gate S15: it read `TWR 4.99 local` at 205 Mm).
        /// </summary>
        double ThrustToWeight { get; }

        /// <summary>Proper (felt) acceleration, m/s².</summary>
        double ProperAcceleration { get; }

        /// <summary>Thrust now, N.</summary>
        double Thrust { get; }

        /// <summary>
        /// The ascent program holds the throttle below full for the max-Q bucket (the dynamic pressure is inside the bucket
        /// that keeps it under the program's limit): the throttle block names the reason, <c>q limit</c>.
        /// </summary>
        bool ThrottleLimitedByDynamicPressure { get; }

        /// <summary>The vehicle flies through air (in flight, density above 0): the air data read-outs show.</summary>
        bool InAir { get; }

        /// <summary>Air-relative Mach number; NaN out of the air or below <see cref="HudSettings.MinimumMach"/>.</summary>
        double Mach { get; }

        /// <summary>Dynamic pressure q, Pa; NaN out of the air.</summary>
        double DynamicPressure { get; }

        /// <summary>Total angle of attack, rad; NaN while q is below <see cref="HudSettings.AngleOfAttackMinimumDynamicPressure"/>.</summary>
        double AngleOfAttack { get; }

        /// <summary>q·α, kPa·deg (<see cref="AerodynamicLoadRule.QAlpha"/>); 0 when either is unknown.</summary>
        double QAlpha { get; }

        /// <summary>
        /// The highest dynamic pressure of this pass through the air, Pa (<see cref="PassPeak"/> over Core's peak-hold: reset each time the
        /// vehicle comes down into the air, UX gate S3); NaN above the air or with no vehicle.
        /// </summary>
        double MaxDynamicPressure { get; }

        /// <summary>The pass began by coming down into the air (an entry): the speed block says PEAK Q and the advisory names the entry.</summary>
        bool PeakDynamicPressureInEntry { get; }

        /// <summary>Max-Q has passed (<see cref="MaxDynamicPressureMarker"/>): the speed block shows its marker.</summary>
        bool MaxQPassed { get; }

        /// <summary>True on the frame max-Q became passed (the advisory's moment).</summary>
        bool MaxQPassedThisFrame { get; }

        /// <summary>A structural model reports this vehicle's loads (<see cref="IStructuralReadout"/>).</summary>
        bool StructureKnown { get; }

        /// <summary>The worst connection's load over its failure load, 0…; NaN when not known.</summary>
        double StructuralLoad { get; }

        /// <summary>
        /// The worst connection's design limit as a fraction of its failure load — where the load bar (scaled to failure)
        /// marks it (1 / Core's <c>StructuralLimitRules.UltimateFactor</c>).
        /// </summary>
        double LoadDesignLimit { get; }

        /// <summary>
        /// The load's grade, decided here once: caution from the design limit (Core's design-limit utilisation ≥ 1), warning
        /// from <see cref="HudSettings.LoadWarning"/> of the failure load; <see cref="StructuralLoadLevel.None"/> when not known.
        /// </summary>
        StructuralLoadLevel LoadLevel { get; }

        /// <summary>The highest <see cref="StructuralLoad"/> of the flight so far; NaN when not known.</summary>
        double StructuralPeak { get; }

        /// <summary>Where the worst load is, e.g. <c>interstage</c>; empty when not known.</summary>
        string LoadConnection { get; }

        /// <summary>The governing load component, e.g. <c>bending</c>; empty when not known.</summary>
        string LoadComponent { get; }

        AttitudeMode HoldMode { get; }

        /// <summary>A checkpoint was restored this frame: the HUD comes back in full, nothing receded (gate S11).</summary>
        bool Restored { get; }

        /// <summary>Remaining propulsive stages, in firing order.</summary>
        IReadOnlyList<HudStage> Stages { get; }

        double TotalDeltaV { get; }

        /// <summary>
        /// With no propulsive stage left (UX gate S7: after the return stage's jettison), what the vehicle is: the first role label from the
        /// current activation on, e.g. <c>S13 CAPSULE</c>; empty while a propulsive stage remains.
        /// </summary>
        string CraftLabel { get; }

        /// <summary>With no propulsive stage left, the propellant still aboard (the capsule's RCS), kg; NaN otherwise.</summary>
        double OnboardPropellant { get; }

        /// <summary>What the next SPACE does (Core's staging rules, UX return-and-entry §3): the prompt's read model.</summary>
        StagingNext Staging { get; }

        /// <summary>
        /// The label of activation <paramref name="activation"/>'s stage, e.g. <c>S9 DESCENT</c> (number and role, built once per
        /// activation and role); empty when out of range.
        /// </summary>
        string StageLabel(int activation);
    }

    /// <summary>HUD-local commands (the frame toggle is a HUD choice, not a flight command).</summary>
    public interface IHudCommands
    {
        void ToggleSpeedFrame();
    }
}
