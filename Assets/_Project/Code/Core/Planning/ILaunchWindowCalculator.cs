using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Launch windows toward a body (reference mission §1.3; the "launch window" read-out). <b>The rule:</b> a due-east launch from
    /// latitude φ puts the parking orbit in the plane whose normal is the site's local north at lift-off (i = |φ|, the site at the
    /// orbit's highest latitude); a translunar coast stays in that plane, so the target must lie in it at the arrival:
    /// <c>N̂_site(t_L) · r̂_target(t_L + transit) = 0</c>. In right ascension α and declination δ:
    /// <c>cos(α_site − α_target) = tan δ_target / tan φ</c> — two lift-off times per sidereal day while |δ_target| &lt; |φ|, none
    /// otherwise (a due-east launch cannot reach the target's declination). Pure; the transit (lift-off to arrival) is the caller's.
    /// </summary>
    public interface ILaunchWindowCalculator
    {
        /// <summary>
        /// The first lift-off time after <paramref name="after"/> from <paramref name="site"/> whose due-east plane holds
        /// <paramref name="target"/> <paramref name="transit"/> seconds later; false when none lies within two sidereal days.
        /// </summary>
        bool TryFindNext(ILaunchSite site, BodyId target, double after, double transit, out LaunchWindow window);
    }
}
