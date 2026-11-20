using Spatium.Core.Bodies;

namespace Spatium.Core.Atmosphere
{
    /// <summary>
    /// The air of each body by altitude. Vacuum (<see cref="AtmosphereSample.Vacuum"/>) at and above a body's atmosphere
    /// height and everywhere on an airless body (<see cref="AtmosphereDefinition.None"/>).
    /// </summary>
    public interface IAtmosphereModel
    {
        /// <summary>The air at geometric <paramref name="altitude"/> (m above the reference radius) of <paramref name="body"/>.</summary>
        AtmosphereSample At(BodyId body, double altitude);
    }
}
