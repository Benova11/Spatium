using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// How a landing leg is drawn (read model over Core's gear and contact state): how far out it is (0 stowed … 1 down) and how
    /// far its strut is compressed under load, m — so the pad drawn stands where the contact model's pad stands.
    /// </summary>
    public interface ILegPoses
    {
        /// <summary>False when <paramref name="part"/> is not a landing leg.</summary>
        bool TryGet(IVehicleReader vehicle, IPartReader part, double time, out float deployment, out float compression);
    }
}
