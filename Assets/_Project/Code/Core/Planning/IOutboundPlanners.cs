using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>The encounter with a target body of the coast from a state through a set of nodes (the predictor and the encounter analysis, copied out).</summary>
    public interface IArrivalReadout
    {
        EncounterArrival Encounter(BodyId body, StateVector state, double time, IReadOnlyList<ManoeuvreNode> nodes, BodyId target, PredictionPrecision precision);
    }

    /// <summary>Proposes the free-return trans-lunar injection from a parking orbit (M4 brief §C; the game's planner and the reference mission).</summary>
    public interface IFreeReturnPlanner
    {
        /// <summary>
        /// The free-return TLI to <paramref name="target"/> from a circular parking orbit (<paramref name="state"/> about its parent at
        /// <paramref name="time"/>), no earlier than <paramref name="earliest"/>: a prograde Δv and its node time. False without a
        /// circumlunar encounter.
        /// </summary>
        bool Solve(BodyId target, StateVector state, double time, double earliest, out double nodeTime, out double deltaV, out EncounterArrival arrival);

        /// <summary>
        /// When a TLI of the first-guess Δv near the geometric node time meets <paramref name="target"/> closest (either side): the arrival a
        /// launch window must hold the target in the plane for. False without an encounter.
        /// </summary>
        bool ClosestPass(BodyId target, StateVector state, double time, double earliest, out double arrivalTime);
    }

    /// <summary>Proposes the mid-course correction on a coast to a target body (RM row 3): the periselene restored, the free return kept, the plane over a site.</summary>
    public interface IArrivalCorrectionPlanner
    {
        /// <summary>
        /// The correction (prograde, normal, radial, m/s) at <paramref name="at"/> on the coast from <paramref name="state"/> (about the target's
        /// parent at <paramref name="time"/>) that puts the periselene on the planned value (its time held at <paramref name="arrivalTime"/>
        /// until a return exists), keeps the free return, and lays the target orbit's plane through <paramref name="site"/> as it stands at
        /// <paramref name="landing"/>.
        /// </summary>
        Vector3d Correct(StateVector state, double time, double at, double arrivalTime, in SurfaceSite site, double landing, out EncounterArrival arrival);
    }

    /// <summary>The passes of an orbit over a surface site and the deorbit for one (M4 brief §D), with the site geometry they share.</summary>
    public interface ISitePassPlanner
    {
        /// <summary>The passes over <paramref name="site"/> of the orbit through <paramref name="state"/> (about the site's body) in the next <paramref name="span"/> seconds.</summary>
        List<SitePass> Passes(in SurfaceSite site, StateVector state, double time, double span);

        /// <summary>The deorbit for a pass at <paramref name="passTime"/>: its time and the prograde Δv (negative) that puts the periapsis on the descent orbit's.</summary>
        double Deorbit(BodyId body, StateVector state, double time, double passTime, out double deorbitTime);

        /// <summary>The site's distance from an orbit plane (unit normal, body-centred inertial) at <paramref name="time"/>, along the surface, m.</summary>
        double Crossrange(in SurfaceSite site, Vector3d normal, double time);

        /// <summary>
        /// The first time after <paramref name="from"/> the Sun crosses <paramref name="elevation"/> over the site (rising or setting) with its
        /// azimuth within the settings' cone behind an approach in the orbit plane of unit normal <paramref name="approachNormal"/> (body-centred
        /// inertial) — for a retrograde orbit near the equator the morning, for a prograde one the afternoon; NaN within 31 days none.
        /// </summary>
        double SunCrossing(in SurfaceSite site, double from, double elevation, Vector3d approachNormal);

        /// <summary>
        /// The Sun's azimuth over <paramref name="site"/> at <paramref name="time"/> off the tail of a ground track along <paramref name="velocity"/>
        /// (body-centred inertial; the body's turn taken out), rad in [0, π]: 0 with the Sun dead behind, π dead ahead.
        /// </summary>
        double SunOffTail(in SurfaceSite site, Vector3d velocity, double time);

        /// <summary>
        /// The velocity over <paramref name="site"/> at <paramref name="time"/> of an orbit in the plane of unit normal <paramref name="planeNormal"/>
        /// (BCI): n × r̂ at the body's surface circular speed — the approach's track there for <see cref="SunOffTail"/>.
        /// </summary>
        Vector3d TrackOver(in SurfaceSite site, Vector3d planeNormal, double time);
    }

    /// <summary>One launch window tried by <see cref="ILunarLaunchPlanner"/>: the window, the free return found from it (if any) and the landing it allows.</summary>
    public readonly struct LaunchCandidate
    {
        public LaunchCandidate(LaunchWindow window, bool found, EncounterArrival arrival, double landing)
        {
            Window = window;
            Found = found;
            Arrival = arrival;
            Landing = landing;
        }

        public LaunchWindow Window { get; }
        public bool Found { get; }
        public EncounterArrival Arrival { get; }

        /// <summary>The landing time the window allows: the Sun's aim clamped to the stay after the arrival, s.</summary>
        public double Landing { get; }
    }

    /// <summary>Chooses the launch opportunity for a landing at a site with the Sun low (the reference mission's rule, Sprint 4 T8).</summary>
    public interface ILunarLaunchPlanner
    {
        /// <summary>
        /// The Sun's aim over <paramref name="site"/> after <paramref name="from"/> fixes the landing; each launch window from
        /// <paramref name="pad"/> before it is refined by the closest pass of a TLI from the parking orbit it gives, then solved for the
        /// free return; the one whose landing comes nearest the aim with the stay in range wins. The aim is the Sun's crossing behind the
        /// approach, first sought for a retrograde arrival; if the window chosen arrives prograde, the search is made once more for that sense
        /// and kept when it finds one. The kept search's windows are added to <paramref name="tried"/>. False when none.
        /// </summary>
        bool Plan(ILaunchSite pad, in SurfaceSite site, double from, List<LaunchCandidate> tried, out LaunchWindow chosen, out double sunAim, out double landing);
    }
}
