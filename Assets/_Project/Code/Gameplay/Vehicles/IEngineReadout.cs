using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// What presentation (sound, read-outs) asks about one part's engine: how hard it is running and which class it belongs to.
    /// Both answers come from their one home — the module query's spooled level and the part data's sea-level rule.
    /// </summary>
    public interface IEngineReadout
    {
        /// <summary>The part's engine output, 0..1: its spooled throttle while it produces thrust (spool-down tail included), else 0.</summary>
        double Level(IPartReader part);

        /// <summary>True when the part carries an engine built for sea level (a booster; <c>EngineModuleData.IsSeaLevelEngine</c>).</summary>
        bool IsSeaLevelEngine(IPartReader part);

        /// <summary>True when the part carries an engine at all.</summary>
        bool HasEngine(IPartReader part);
    }
}
