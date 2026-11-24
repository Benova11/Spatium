using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The landing column's read model (planning UX §7.1–§7.6, §12 "Surface", "Site", "Legs / contact"): what the surface column, the
    /// STOP gauge, the cross-pointer, HVR, LEGS, the contact light, the touchdown report and the site row show, with the decisions
    /// (<see cref="SurfaceColumnRules"/>, <see cref="LegStateRule"/>, <see cref="TouchdownMessages"/>) taken once here. SI and radians;
    /// NaN means not applicable (the UI shows —). Refreshed once per frame after the flight HUD's model; never formatted here.
    /// </summary>
    public interface ILandingHudModel
    {
        /// <summary>The surface column replaces the atmosphere column (airless body below its surface-frame ceiling, or DESCENT flying).</summary>
        bool SurfaceColumn { get; }

        /// <summary><c>RDR</c>: the lowest contact point's height above the terrain below it, m.</summary>
        double RadarAltitude { get; }

        /// <summary><c>RDR</c> is the primary altitude (below the HUD's radar-primary height on an airless body).</summary>
        bool RadarPrimary { get; }

        /// <summary>m/s, positive up, surface frame.</summary>
        double VerticalSpeed { get; }

        /// <summary>VS descends faster than RDR / the caution time below the cross-pointer height.</summary>
        bool DescentRateCaution { get; }

        /// <summary>m/s, surface frame.</summary>
        double HorizontalSpeed { get; }

        /// <summary><c>TTI</c>: ballistic time to the terrain, s; NaN when there is no impact on the path.</summary>
        double TimeToImpact { get; }

        /// <summary><c>TTI</c> as the row shows it (UX gate S6 re-run N4; Core's <c>SurfaceReadout.ShownTimeToImpact</c>): only coasting down, NaN otherwise.</summary>
        double TimeToImpactShown { get; }

        /// <summary>DESCENT's own time to touchdown (Core's <c>DescentTimeToGo</c>), s; NaN where its guidance gives none (ARMED, BRAKING).</summary>
        double TouchdownIn { get; }

        /// <summary>The ballistic speed at the terrain, m/s (the STOP warning's "at 64 m/s"); NaN with no impact.</summary>
        double ImpactSpeed { get; }

        /// <summary>Core's stop height applies (not while braking with the horizontal speed above the vertical one).</summary>
        bool StopShown { get; }

        /// <summary><c>STOP</c>, m (+∞ when full thrust cannot stop).</summary>
        double StopHeight { get; }

        /// <summary>
        /// <c>STOP +9.8 km above terrain</c> (S6 UX gate blocker 1): where the full-thrust stop ends over the ground below, RDR − STOP, m
        /// (Core's <c>SurfaceReadout.StopClearance</c>); negative: it cannot stop above the terrain; −∞ when it cannot stop at all; NaN when not shown.
        /// </summary>
        double StopClearance { get; }

        /// <summary>The STOP warning's numbers: seconds until the full-thrust path meets the ground still moving, and the speed there (Core's,
        /// along that path; the ballistic <see cref="TimeToImpact"/> / <see cref="ImpactSpeed"/> where the path was not followed that far). NaN otherwise.</summary>
        double StopImpactTime { get; }

        /// <inheritdoc cref="StopImpactTime"/>
        double StopImpactSpeed { get; }

        /// <summary>STOP / RDR, the gauge's fill.</summary>
        double StopFraction { get; }

        ReadoutLevel StopLevel { get; }

        /// <summary>
        /// Review N6: on a powered landing the ground ahead is a touchdown, not an impact — the engine firing and full thrust still able to stop
        /// above it (STOP shown, below its warning). The one home of that classification (the warp line's next event reads it).
        /// </summary>
        bool PoweredTouchdown { get; }

        /// <summary><c>IGN in</c>: seconds of coasting left before a full-thrust stop; NaN when not shown (engine firing, no impact).</summary>
        double IgnitionIn { get; }

        /// <summary>The cross-pointer shows (below its radar height).</summary>
        bool CrossPointer { get; }

        /// <summary>Horizontal surface velocity along the vehicle's forward (+Y) and right (+X) axes, m/s.</summary>
        double ForwardSpeed { get; }

        double LateralSpeed { get; }

        /// <summary>The cross-pointer's full scale, m/s.</summary>
        double CrossPointerScale { get; }

        /// <summary><c>HVR</c>: hover time on the current stage, s; NaN when it cannot hover.</summary>
        double HoverTime { get; }

        /// <summary>Full thrust cannot hold a hover (hover throttle above 1).</summary>
        bool CannotHover { get; }

        /// <summary>The vehicle's legs in part order (empty: no legs).</summary>
        IReadOnlyList<LegReadout> Legs { get; }

        /// <summary>The legs' row word: the most advanced state among them.</summary>
        LegState LegsSummary { get; }

        /// <summary>The longest travel left among the moving legs, s (<c>DEPLOYING 6s</c>).</summary>
        double LegsSecondsLeft { get; }

        /// <summary>The <c>CONTACT</c> light: a pad or the hull touches the ground (touchdown in progress or loaded).</summary>
        bool Contact { get; }

        /// <summary>The vehicle is landed (settled, held on the surface).</summary>
        bool Landed { get; }

        /// <summary>An ASCENT from the surface is flying: the landing rows (HVR, STOP, SITE, LEGS) give way to the ascent's (gate S9).</summary>
        bool Ascending { get; }

        /// <summary>The SURFACE block shows (landed; UX return-and-entry §5.1): it replaces the ORBIT block.</summary>
        bool HasStay { get; }

        /// <summary>The stay read-out (Core's); meaningful with <see cref="HasStay"/>.</summary>
        Spatium.Core.Contact.SurfaceStayReadout Stay { get; }

        /// <summary>The body the SURFACE block names (the reference body's display name).</summary>
        string StayBodyName { get; }

        /// <summary>The parent body's display name for the second sky row (<c>EARTH</c>); empty when none.</summary>
        string StayParentName { get; }

        /// <summary>The live tip check: the centre of mass leans past the support polygon's edge now.</summary>
        bool Tipping { get; }

        /// <summary>The tilt from the local vertical now, rad (Core's <c>SurfaceReadout.Tilt</c>).</summary>
        double Tilt { get; }

        /// <summary>The tilt at which it tips over on level ground, rad; NaN without three pads down (Core's <c>SurfaceReadout.RigidTipLimit</c>).</summary>
        double TipAngleLimit { get; }

        /// <summary>The last finished touchdown on this vehicle (null before the first).</summary>
        TouchdownReport Touchdown { get; }

        /// <summary>Bumped when a new touchdown report arrives (the alert's moment).</summary>
        int TouchdownSerial { get; }

        /// <summary>What <see cref="Touchdown"/> says (cause and limit).</summary>
        TouchdownMessage TouchdownMessage { get; }

        /// <summary>The vehicle's target is a landing site and its read-outs are valid.</summary>
        bool HasSite { get; }

        /// <summary>Core's site read-outs (range, slope, Sun …), refreshed a few times a second.</summary>
        SiteReadout Site { get; }

        /// <summary>The Sun's elevation over the site when the vehicle next passes it, rad (UX §7.4 "21° in 1d").</summary>
        double SiteSunAtArrival { get; }

        ReadoutLevel SiteSlopeLevel { get; }

        /// <summary>The horizontal surface velocity's direction (BCI unit), or zero below Core's floor (<c>SurfaceReadout.HeadingSpeedFloor</c>; the ground-relative chase).</summary>
        Vector3d SurfaceHeading { get; }

        /// <summary>The program's phase when DESCENT flies (TERMINAL trim feedback, APPROACH redesignation); None otherwise.</summary>
        ProgramPhase DescentPhase { get; }
    }
}
