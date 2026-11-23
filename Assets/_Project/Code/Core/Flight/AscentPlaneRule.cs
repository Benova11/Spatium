using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The plane a surface ascent flies into (M5 brief §A "The plane rule"): the one through the site and the return's outgoing asymptote,
    /// so TEI needs no plane change.
    /// </summary>
    public interface IAscentPlaneRule
    {
        /// <summary>The target plane's unit normal (inertial) for a lift-off from <paramref name="site"/> (BCI) on <paramref name="body"/> at <paramref name="liftOff"/>.</summary>
        Vector3d PlaneNormal(BodyId body, Vector3d site, double liftOff);

        /// <summary>The return's outgoing asymptote (unit, inertial) the rule aims the plane for, for a lift-off at <paramref name="liftOff"/>; zero without one.</summary>
        Vector3d Asymptote(BodyId body, double liftOff);
    }

    /// <summary>
    /// The reference <see cref="IAscentPlaneRule"/>: n̂ = ±unit(r̂_site × v̂∞(t_TEI)), t_TEI = lift-off + <see cref="SurfaceAscentSettings.TeiDelay"/>,
    /// v̂∞ from <see cref="IReturnAsymptote"/> for the planning return time; the sign so that n̂·ω̂_body is positive for
    /// <see cref="AscentPlaneSense.Prograde"/>, negative for retrograde. Without a return (a body with no parent corridor) or with the site
    /// along v̂∞, the due-east (or due-west) plane through the site.
    /// </summary>
    public sealed class AscentPlaneRule : IAscentPlaneRule
    {
        readonly IReturnAsymptote _asymptote;
        readonly IBodyFrames _frames;
        readonly ReturnPlanningSettings _returns;
        readonly SurfaceAscentSettings _settings;

        public AscentPlaneRule(IReturnAsymptote asymptote, IBodyFrames frames, ReturnPlanningSettings returns, SurfaceAscentSettings settings)
        {
            _asymptote = asymptote;
            _frames = frames;
            _returns = returns;
            _settings = settings;
        }

        public Vector3d Asymptote(BodyId body, double liftOff) =>
            _asymptote.TryGet(body, liftOff + _settings.TeiDelay, _returns.ReturnTime, out Vector3d excess) ? excess.Normalized : Vector3d.Zero;

        public Vector3d PlaneNormal(BodyId body, Vector3d site, double liftOff)
        {
            Vector3d up = site.Normalized;
            Vector3d spin = _frames.AngularVelocity(body).Normalized;
            Vector3d normal = Vector3d.Cross(up, Asymptote(body, liftOff));
            if (normal.SqrMagnitude < 1e-8)
            {
                // Due east: the plane through the site and the spin's eastward direction there.
                normal = Vector3d.Cross(up, Vector3d.Cross(spin, up));
            }

            normal = normal.Normalized;
            double sign = _settings.Sense == AscentPlaneSense.Prograde ? 1.0 : -1.0;
            return Vector3d.Dot(normal, spin) * sign >= 0 ? normal : -normal;
        }
    }
}
