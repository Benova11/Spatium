namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home of the support rule for a held vehicle (on the pad, landed): which of its parts carry the support.
    /// The structural model puts the support reaction on them; a split keeps the hold only in the piece that has one.
    /// </summary>
    public interface IVehicleSupport
    {
        /// <summary>
        /// Marks in <paramref name="supported"/> (indexed like <c>vehicle.Parts</c>, at least that long) the parts that carry
        /// <paramref name="vehicle"/>'s support, and returns how many there are (0 if nothing can be told to carry it).
        /// Allocation-free.
        /// </summary>
        int MarkSupported(VehicleState vehicle, bool[] supported);
    }
}
