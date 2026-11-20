namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The common type of every module definition (engine, tank, decoupler, …). A new module kind is a new definition
    /// type plus the phase that reads it; each definition creates its own runtime state, so the factory never switches
    /// on a kind.
    /// </summary>
    public interface IPartModuleDefinition
    {
        /// <summary>A fresh runtime state for one part instance carrying this module.</summary>
        IPartModuleState CreateState();
    }
}
