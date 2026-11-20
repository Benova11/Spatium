namespace Spatium.Core.Assembly
{
    /// <summary>Builds the <see cref="StagingTopology"/> both auto-staging and the staging checks reason over (one home).</summary>
    public interface IStagingTopologyBuilder
    {
        StagingTopology Build(VehicleDesign design);
    }
}
