namespace Spatium.Core.Assembly
{
    /// <summary>What the ghost's placement would change (UX §4.1 step 2), from the same edit the click commits.</summary>
    public interface IPlacementPreview
    {
        /// <summary>
        /// The effect of <paramref name="placement"/> on <paramref name="design"/>: <see cref="IDesignOperations.Place"/> run on a
        /// copy (the value <see cref="IVehicleDesignEditor.Place"/> then commits), and the stage figures before and after.
        /// </summary>
        PlacementPreview Preview(VehicleDesign design, DesignPlacement placement);
    }
}
