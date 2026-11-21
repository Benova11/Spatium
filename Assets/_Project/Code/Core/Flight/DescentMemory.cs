using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The memory of the DESCENT program (<see cref="DescentProgram"/>), carried from step to step on the vehicle's
    /// <see cref="FlightProgramState.Descent"/> (saved) — the program keeps no state (rules §11.1). A plain value; <c>default</c> is "not run
    /// yet" (<see cref="Phase"/> None). Body-fixed vectors are in <see cref="Body"/>'s body-fixed frame (SI).
    /// </summary>
    public struct DescentMemory
    {
        /// <summary><see cref="ProgramPhase.DescentArmed"/> … <see cref="ProgramPhase.DescentLanded"/>; None before the first run.</summary>
        public ProgramPhase Phase;

        /// <summary>The body landed on (the vehicle's reference body at engagement).</summary>
        public BodyId Body;

        /// <summary>The site the program flies to (latitude, longitude, rad): the target site, or the one it chose on the track.</summary>
        public double SiteLatitude, SiteLongitude;

        /// <summary>
        /// APPROACH: the site (latitude, longitude, rad) when APPROACH began — the reachable footprint's centre; redesignations are measured
        /// from it, so they add up (S4 T11).
        /// </summary>
        public double ApproachSiteLatitude, ApproachSiteLongitude;

        /// <summary>The approach direction at the site, body-fixed unit, level (frozen at PDI: the gates lie uprange along it).</summary>
        public Vector3d Downrange;

        /// <summary>The predicted (ARMED) or actual PDI time, s.</summary>
        public double PdiTime;

        /// <summary>When the PDI prediction was last refreshed, s.</summary>
        public double PdiCheckedAt;

        /// <summary>The guidance's last time-to-go to its gate, s.</summary>
        public double TimeToGo;

        /// <summary>BRAKING's throttle: the nominal one at PDI, then as the downrange trim moves it (the braking solution itself is <see cref="FlightProgramState.Guidance"/>).</summary>
        public double BrakingThrottle;

        /// <summary>When the required throttle last went above full (NaN while it is within reach), s.</summary>
        public double SaturatedSince;

        /// <summary>Sensed Δv at PDI, m/s (the Δv used is |∫| along the path, accumulated in <see cref="DeltaVUsed"/>).</summary>
        public Vector3d SensedAtPdi;

        /// <summary>Δv spent since PDI (Σ |Δ sensed| per step), m/s.</summary>
        public double DeltaVUsed;

        /// <summary>The sensed Δv at the last step (for <see cref="DeltaVUsed"/>).</summary>
        public Vector3d SensedLast;

        /// <summary>TERMINAL: the pilot's trim on the descent-rate target, m/s (+ = slower descent).</summary>
        public double RateTrim;

        /// <summary>CONTACT: the first pad contact's time and sink rate.</summary>
        public double ContactTime, SinkAtContact;

        /// <summary>Steps in BRAKING, and those of them with the required throttle above full (brief §D: saturated &lt; 5 %).</summary>
        public int BrakingSteps, SaturatedSteps;

        /// <summary>BRAKING: cycles in a row whose solution was unusable (non-finite or negative t_go); it gives up at the settings' limit.</summary>
        public int DivergedSteps;
    }
}
