using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Sky
{
    /// <summary>
    /// The one rule for which body the sky draws as its planet and which as its companion (ADR-0021, Sprint 4 T7). The planet is
    /// the floating origin's body — the focus's reference body, so the hand-over is the sphere-of-influence change: the Earth
    /// until the Moon's sphere of influence, the Moon inside it. An airless planet is the same sky with zero air. The companion
    /// is the planet's largest moon (its first child), or for a moon its parent planet; a planet of the Sun with no moons has
    /// none. Everything else is a light: the Sun.
    /// </summary>
    public interface ISkyBodySelection
    {
        /// <summary>The sky's bodies for an origin in <paramref name="originBody"/>'s frame, <paramref name="altitude"/> m above its datum.</summary>
        SkyBodies Select(BodyId originBody, double altitude);
    }
}
