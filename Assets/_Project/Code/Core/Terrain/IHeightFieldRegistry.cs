using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The writer side of <see cref="IHeightFieldSource"/>: the engine side's session start loads each body's height data
    /// (through the asset service) and registers it here before the simulation runs.
    /// </summary>
    public interface IHeightFieldRegistry
    {
        /// <summary>Sets (or replaces) <paramref name="body"/>'s height field.</summary>
        void Register(BodyId body, BodyHeightField field);
    }
}
