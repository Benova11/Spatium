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
        public HudStage(string label, double propellantFraction, double deltaV, double burnTime, bool current)
        {
            Label = label;
            PropellantFraction = propellantFraction;
            DeltaV = deltaV;
            BurnTime = burnTime;
            Current = current;
        }

        /// <summary>e.g. <c>S1 BOOSTER</c>: the activation number and the engine.</summary>
        public string Label { get; }

        /// <summary>0..1.</summary>
        public double PropellantFraction { get; }

        /// <summary>Vacuum Δv, m/s.</summary>
        public double DeltaV { get; }

        /// <summary>Burn time at full throttle, s.</summary>
        public double BurnTime { get; }

        /// <summary>The stage burning now, or the next to light when none is.</summary>
        public bool Current { get; }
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

        /// <summary>The flight computer's ascent program is flying.</summary>
        bool AscentEngaged { get; }

        /// <summary>The ascent program finished on its own: the orbit is reached and it has disengaged itself.</summary>
        bool AscentCompleted { get; }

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
        /// the body's surface-frame ceiling (an underground periapsis is expected during ascent), and not while the ascent
        /// program is engaged (it is flying to orbit). Alerts and the periapsis colour both follow it.
        /// </summary>
        bool TrajectoryAlertsArmed { get; }

        bool ClosedOrbit { get; }
        double ApoapsisAltitude { get; }
        double PeriapsisAltitude { get; }
        double TimeToApoapsis { get; }
        double TimeToPeriapsis { get; }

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

        /// <summary>Thrust over local weight.</summary>
        double ThrustToWeight { get; }

        /// <summary>Proper (felt) acceleration, m/s².</summary>
        double ProperAcceleration { get; }

        /// <summary>Thrust now, N.</summary>
        double Thrust { get; }

        AttitudeMode HoldMode { get; }

        /// <summary>Remaining propulsive stages, in firing order.</summary>
        IReadOnlyList<HudStage> Stages { get; }

        double TotalDeltaV { get; }

        StageActivation NextActivation { get; }
    }

    /// <summary>HUD-local commands (the frame toggle is a HUD choice, not a flight command).</summary>
    public interface IHudCommands
    {
        void ToggleSpeedFrame();
    }
}
