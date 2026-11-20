namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The ghost's preview: the design as it would be after placing a part (with its symmetry copies, and auto-staging
    /// re-run when on), compared with the design now — without changing the editor's design.
    /// </summary>
    public interface IPlacementPreview
    {
        /// <summary>The effect of adding <paramref name="partId"/> by <paramref name="ownNodeId"/> at <paramref name="target"/> with <paramref name="symmetry"/> copies.</summary>
        PlacementPreview Preview(VehicleDesign design, string partId, string ownNodeId, AttachTarget target, int symmetry);
    }
}
