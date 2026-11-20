namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The one table from a part to its <see cref="StageAction"/> (rules §7: category checks behind one query). A part with a
    /// fairing module, or a decoupler mounted on a shared plane (a shell standing on the node it encloses, LV-1's fairing),
    /// jettisons; another decoupler separates; an engine ignites; a launch clamp releases; a parachute deploys.
    /// </summary>
    public interface IStageActionTable
    {
        /// <summary>The action of part <paramref name="instanceId"/> of <paramref name="design"/>; <see cref="StageAction.None"/> if it has none.</summary>
        StageAction ActionOf(VehicleDesign design, int instanceId);
    }
}
