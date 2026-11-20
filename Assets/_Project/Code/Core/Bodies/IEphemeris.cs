using Spatium.Core.Orbits;

namespace Spatium.Core.Bodies
{
    /// <summary>Where the bodies are. Bodies are always on rails.</summary>
    public interface IEphemeris
    {
        /// <summary>The state of <paramref name="body"/> in its parent's BCI frame at <paramref name="time"/>; zero for the root.</summary>
        StateVector StateRelativeToParent(BodyId body, double time);

        /// <summary>The state of <paramref name="body"/> in <paramref name="origin"/>'s BCI frame at <paramref name="time"/>.</summary>
        StateVector StateRelativeTo(BodyId body, BodyId origin, double time);
    }
}
