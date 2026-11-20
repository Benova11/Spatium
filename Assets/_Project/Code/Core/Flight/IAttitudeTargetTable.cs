namespace Spatium.Core.Flight
{
    /// <summary>The one mode → strategy table (OCP: a new mode is a new entry, no switch elsewhere).</summary>
    public interface IAttitudeTargetTable
    {
        IAttitudeTarget For(AttitudeMode mode);
    }
}
