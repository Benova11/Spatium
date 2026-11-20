namespace Spatium.Core.Assembly
{
    /// <summary>The outcome of a pure design operation: the new design (the input when refused) and the result.</summary>
    public readonly struct DesignEdit
    {
        public DesignEdit(VehicleDesign design, EditResult result)
        {
            Design = design;
            Result = result;
        }

        public VehicleDesign Design { get; }
        public EditResult Result { get; }
    }
}
