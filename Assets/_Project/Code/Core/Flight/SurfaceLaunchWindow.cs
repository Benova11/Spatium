using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// One lift-off time on the surface launch window (UX §5.2, §17 <c>ascent_window.samples[]</c>): the plane rule's plane then (its
    /// inclination to the moon's orbit plane), its out-of-plane angle to the return's asymptote at the TEI it is aimed for and the TEI Δv
    /// from it; and the same for a due-east launch (the fixed-azimuth case: what launching without the rule would cost). SI, rad.
    /// </summary>
    public readonly struct SurfaceLaunchSample
    {
        public SurfaceLaunchSample(double liftOffTime, double planeInclination, double outOfPlane, double teiDeltaV, double dueEastOutOfPlane,
            double dueEastTeiDeltaV)
        {
            LiftOffTime = liftOffTime;
            PlaneInclination = planeInclination;
            OutOfPlane = outOfPlane;
            TeiDeltaV = teiDeltaV;
            DueEastOutOfPlane = dueEastOutOfPlane;
            DueEastTeiDeltaV = dueEastTeiDeltaV;
        }

        public double LiftOffTime { get; }

        /// <summary>The plane rule's orbit plane's inclination to the moon's orbit plane, rad.</summary>
        public double PlaneInclination { get; }

        /// <summary>The asymptote's angle out of the rule's plane at the aimed TEI, rad (≈ 0: the window is always open, brief §A).</summary>
        public double OutOfPlane { get; }

        /// <summary>TEI from the 100 km orbit in that plane, m/s (brief §B cosine rule, Δi = <see cref="OutOfPlane"/>).</summary>
        public double TeiDeltaV { get; }

        /// <summary>A due-east launch's plane: the asymptote's angle out of it, rad, and TEI from it, m/s.</summary>
        public double DueEastOutOfPlane { get; }

        public double DueEastTeiDeltaV { get; }
    }

    /// <summary>The surface launch window read-out: the samples, lift-off now, the best, and the time to the next in-plane due-east opportunity.</summary>
    public readonly struct SurfaceLaunchWindowReadout
    {
        public SurfaceLaunchWindowReadout(in SurfaceLaunchSample now, in SurfaceLaunchSample best, double timeToInPlane)
        {
            Now = now;
            Best = best;
            TimeToInPlane = timeToInPlane;
        }

        /// <summary>Lift-off now (the plane error now: <see cref="SurfaceLaunchSample.OutOfPlane"/>; the Δv cost of launching now: its TEI Δv).</summary>
        public SurfaceLaunchSample Now { get; }

        /// <summary>The sample with the least TEI Δv under the plane rule.</summary>
        public SurfaceLaunchSample Best { get; }

        /// <summary>Time from now to the sample whose due-east plane holds the asymptote best (the fixed-azimuth window), s.</summary>
        public double TimeToInPlane { get; }
    }

    /// <summary>The lunar ascent window (UX §5.2): lift-off now and every step after it.</summary>
    public interface ISurfaceLaunchWindow
    {
        /// <summary>Fills <paramref name="into"/> with lift-off at <paramref name="from"/> and every <paramref name="step"/> s after it, from <paramref name="site"/> on <paramref name="body"/>.</summary>
        SurfaceLaunchWindowReadout Sample(BodyId body, GeodeticCoordinate site, double from, double step, SurfaceLaunchSample[] into);
    }

    /// <summary>
    /// The reference <see cref="ISurfaceLaunchWindow"/>: for each lift-off time t the site's direction r̂ (inertial), the plane rule's n̂(t)
    /// (<see cref="IAscentPlaneRule"/>) and the asymptote v̂∞ it aims for (at t + the TEI delay); Δi = asin(|n̂·v̂∞|); TEI Δv =
    /// √(v_c² + v_p² − 2v_c·v_p·cos Δi) with v_c the circular speed 100 km up (the ascent's apoapsis) and v_p = √(v∞² + 2μ/r) (brief §B);
    /// the due-east plane n̂_E = unit(r̂ × (ω̂ × r̂)) likewise.
    /// </summary>
    public sealed class SurfaceLaunchWindow : ISurfaceLaunchWindow
    {
        readonly IAscentPlaneRule _plane;
        readonly Planning.IReturnAsymptote _asymptote;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly SurfaceAscentSettings _settings;
        readonly Planning.ReturnPlanningSettings _returns;

        public SurfaceLaunchWindow(IAscentPlaneRule plane, Planning.IReturnAsymptote asymptote, IBodyFrames frames, IBodyCatalog bodies, IEphemeris ephemeris,
            SurfaceAscentSettings settings, Planning.ReturnPlanningSettings returns)
        {
            _plane = plane;
            _asymptote = asymptote;
            _frames = frames;
            _bodies = bodies;
            _ephemeris = ephemeris;
            _settings = settings;
            _returns = returns;
        }

        public SurfaceLaunchWindowReadout Sample(BodyId body, GeodeticCoordinate site, double from, double step, SurfaceLaunchSample[] into)
        {
            CelestialBodyDefinition definition = _bodies.Get(body);
            double mu = definition.GravitationalParameter, r = definition.Radius + _settings.ApoapsisAltitude;
            double circular = System.Math.Sqrt(mu / r);
            int best = 0, inPlane = 0;
            for (int i = 0; i < into.Length; i++)
            {
                double t = from + i * step;
                Vector3d up = _frames.SurfacePosition(body, site, t).Normalized;
                Vector3d normal = _plane.PlaneNormal(body, up, t);
                Vector3d spin = _frames.AngularVelocity(body).Normalized;
                Vector3d east = Vector3d.Cross(up, Vector3d.Cross(spin, up)).Normalized;
                _asymptote.TryGet(body, t + _settings.TeiDelay, _returns.ReturnTime, out Vector3d excess);
                Vector3d direction = excess.Normalized;
                double vp = System.Math.Sqrt(excess.SqrMagnitude + 2.0 * mu / r);
                double outOfPlane = System.Math.Asin(MathD.Clamp(System.Math.Abs(Vector3d.Dot(normal, direction)), 0, 1));
                double eastOut = System.Math.Asin(MathD.Clamp(System.Math.Abs(Vector3d.Dot(east, direction)), 0, 1));
                into[i] = new SurfaceLaunchSample(t, Vector3d.Angle(normal, MoonPole(body, t)), outOfPlane, Tei(circular, vp, outOfPlane), eastOut,
                    Tei(circular, vp, eastOut));
                best = into[i].TeiDeltaV < into[best].TeiDeltaV ? i : best;
                inPlane = into[i].DueEastOutOfPlane < into[inPlane].DueEastOutOfPlane ? i : inPlane;
            }

            return into.Length == 0 ? default : new SurfaceLaunchWindowReadout(into[0], into[best], into[inPlane].LiftOffTime - from);
        }

        static double Tei(double circular, double periapsis, double planeChange) =>
            System.Math.Sqrt(circular * circular + periapsis * periapsis - 2.0 * circular * periapsis * System.Math.Cos(planeChange));

        /// <summary>The pole of the body's own orbit about its parent (its orbit plane's normal), inertial.</summary>
        Vector3d MoonPole(BodyId body, double time)
        {
            Orbits.StateVector state = _ephemeris.StateRelativeToParent(body, time);
            return Vector3d.Cross(state.Position, state.Velocity).Normalized;
        }
    }
}
