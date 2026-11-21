using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The encounter read-out of a path (UX §12 "Encounter"; brief §C "Read-outs the map must show"), filled by
    /// <see cref="IEncounterAnalysis"/> into a caller-owned instance (no allocation per refresh). SI, radians, absolute
    /// times (s since J2000; subtract now for "in …"). NaN where a field does not apply.
    /// </summary>
    public sealed class EncounterReadout
    {
        /// <summary><c>encounter.kind</c>.</summary>
        public EncounterKind Kind { get; internal set; }

        /// <summary><c>.body_id</c>: the body encountered (the target, or with no target the first body whose region the path enters).</summary>
        public BodyId Body { get; internal set; }

        /// <summary><c>.time_s</c>: the headline time — SOI entry, closest approach, or impact.</summary>
        public double Time { get; internal set; } = double.NaN;

        /// <summary>The SOI entry time (the "encounter marker"); NaN without one.</summary>
        public double SoiEntryTime { get; internal set; } = double.NaN;

        /// <summary>The SOI exit time; NaN when the path does not leave (or ends first).</summary>
        public double SoiExitTime { get; internal set; } = double.NaN;

        /// <summary><c>.ca_distance_m</c>: closest centre distance to the body, m (inside its SOI, the periapsis radius).</summary>
        public double ClosestDistance { get; internal set; } = double.NaN;

        /// <summary>Time of <see cref="ClosestDistance"/>.</summary>
        public double ClosestTime { get; internal set; } = double.NaN;

        /// <summary>The arrival conic's periapsis time (it may lie beyond an impact: compare <see cref="ImpactTime"/>); NaN when the conic is already past periapsis.</summary>
        public double PeriapsisTime { get; internal set; } = double.NaN;

        /// <summary><c>.pe_alt_m</c>: periapsis altitude above the datum (reference radius), m — of the arrival conic, even when it lies underground.</summary>
        public double PeriapsisAltitude { get; internal set; } = double.NaN;

        /// <summary>Periapsis altitude above the terrain directly below the periapsis point, m (brief §C, §E).</summary>
        public double PeriapsisTerrainAltitude { get; internal set; } = double.NaN;

        /// <summary>Speed at periapsis relative to the body, m/s.</summary>
        public double PeriapsisSpeed { get; internal set; } = double.NaN;

        /// <summary><c>.inclination_rad</c>: the arrival conic's inclination to the body's equator, rad in [0, π].</summary>
        public double Inclination { get; internal set; } = double.NaN;

        /// <summary>The arrival conic's inclination to the body's own orbit plane (about its parent), rad in [0, π].</summary>
        public double InclinationToOrbitPlane { get; internal set; } = double.NaN;

        /// <summary><c>.is_retrograde</c>: <see cref="Inclination"/> &gt; 90°.</summary>
        public bool IsRetrograde { get; internal set; }

        /// <summary><c>.v_inf_mps</c>: hyperbolic excess speed at the body, √(2ε), m/s; NaN for a bound arrival.</summary>
        public double VInfinity { get; internal set; } = double.NaN;

        /// <summary>When the path ends on the body's terrain: the impact time; NaN otherwise.</summary>
        public double ImpactTime { get; internal set; } = double.NaN;

        /// <summary>True when the path leaves the body's region back into the body it came from (a flyby with a return patch).</summary>
        public bool HasReturn { get; internal set; }

        /// <summary>The body returned to (the origin), when <see cref="HasReturn"/>.</summary>
        public BodyId ReturnBody { get; internal set; }

        /// <summary><c>.return_pe_alt_m</c>: the return conic's next periapsis altitude above the origin's datum, m; NaN without a return.</summary>
        public double ReturnPeriapsisAltitude { get; internal set; } = double.NaN;

        /// <summary>The return periapsis lies below the origin's atmosphere top: the vehicle meets the air — in the corridor or not.</summary>
        public bool ReturnsToAtmosphere { get; internal set; }

        /// <summary>Where the return's γ_EI falls against the origin's entry corridor (<see cref="Bodies.AtmosphereDefinition.Entry"/>).</summary>
        public EntryCorridorFit ReturnEntryCorridor { get; internal set; }

        /// <summary>γ_EI within the origin's entry corridor (Earth −7.4° … −5.2°, NASA TN D-6725): flyable entry with no further burn.</summary>
        public bool InEntryCorridor => ReturnEntryCorridor == EntryCorridorFit.InCorridor;

        /// <summary>
        /// <c>.is_free_return</c> (UX §3.4 RESULT, brief §C): the same as <see cref="InEntryCorridor"/> — a return that skips out
        /// or comes in too steep is not a free return (it only <see cref="ReturnsToAtmosphere"/>).
        /// </summary>
        public bool IsFreeReturn => InEntryCorridor;

        /// <summary>
        /// γ_EI: the flight-path angle (rad, negative descending) where the return conic crosses the origin's entry interface
        /// inbound — M5's corridor read-out; NaN when it does not reach it or the return stays above the atmosphere.
        /// </summary>
        public double ReturnEntryFlightPathAngle { get; internal set; } = double.NaN;

        /// <summary>
        /// <c>.target_ghost_pos</c>: the body's position relative to its parent at <see cref="Time"/> (parent BCI), m. The map
        /// re-expresses it in its draw frame (the ghost "at SOI entry / CA").
        /// </summary>
        public Vector3d BodyPositionInParentFrame { get; internal set; }

        /// <summary><c>.vehicle_pos_at_ca</c>: the vehicle relative to the body's parent at <see cref="ClosestTime"/> (parent BCI), m.</summary>
        public Vector3d VehiclePositionInParentFrame { get; internal set; }

        /// <summary>The prediction patch the encounter is read from (the patch inside the SOI, or the CA's patch); −1 for none.</summary>
        public int PatchIndex { get; internal set; } = -1;

        /// <summary>Resets every field to "nothing to report".</summary>
        public void Clear()
        {
            Kind = EncounterKind.None;
            Body = BodyId.None;
            Time = SoiEntryTime = SoiExitTime = ClosestDistance = ClosestTime = double.NaN;
            PeriapsisTime = PeriapsisAltitude = PeriapsisTerrainAltitude = PeriapsisSpeed = double.NaN;
            Inclination = InclinationToOrbitPlane = VInfinity = ImpactTime = double.NaN;
            IsRetrograde = false;
            HasReturn = false;
            ReturnBody = BodyId.None;
            ReturnPeriapsisAltitude = ReturnEntryFlightPathAngle = double.NaN;
            ReturnsToAtmosphere = false;
            ReturnEntryCorridor = EntryCorridorFit.None;
            BodyPositionInParentFrame = Vector3d.Zero;
            VehiclePositionInParentFrame = Vector3d.Zero;
            PatchIndex = -1;
        }
    }
}
