using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The target commands (UX §2.1, key Y): one target per vehicle, saved with it.</summary>
    public interface ITargetEditor
    {
        /// <summary>Sets <paramref name="vehicle"/>'s target; false (nothing changed) for an unknown vehicle or body.</summary>
        bool SetTarget(VehicleId vehicle, PlanTarget target);

        /// <summary>Clears <paramref name="vehicle"/>'s target; false for an unknown vehicle.</summary>
        bool ClearTarget(VehicleId vehicle);
    }
}
