using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The HUD's questions about a part (rules §7: category checks behind one query service): its engine's condition and
    /// restarts left, and the label alerts name it by. Allocation-free once each part kind has been labelled.
    /// </summary>
    public interface IHudPartQuery
    {
        /// <summary>The part's engine; <see cref="EngineCondition.None"/> when it has none.</summary>
        EngineStatus Engine(IPartReader part);

        /// <summary>The part's name as alerts write it, e.g. <c>Payload fairing</c> (a cached instance per part kind).</summary>
        string Name(IPartReader part);

        /// <summary>The part's name inside a sentence, lower case, e.g. <c>interstage</c> (a cached instance per part kind).</summary>
        string Label(IPartReader part);
    }
}
