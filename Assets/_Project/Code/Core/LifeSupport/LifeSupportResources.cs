using Spatium.Core.Vehicles;

namespace Spatium.Core.LifeSupport
{
    /// <summary>The life-support consumables' resource ids (sim architecture §5 names; the stores on parts name them).</summary>
    public static class LifeSupportResources
    {
        public static readonly ResourceId Oxygen = new ResourceId("oxygen");
        public static readonly ResourceId Water = new ResourceId("water");
        public static readonly ResourceId Food = new ResourceId("food");
        public static readonly ResourceId LithiumHydroxide = new ResourceId("lioh");
    }
}
