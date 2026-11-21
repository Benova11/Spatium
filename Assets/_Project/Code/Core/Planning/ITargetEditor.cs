using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>The target commands (UX §2.1, key Y): one target per vehicle, saved with it.</summary>
    public interface ITargetEditor
    {
        /// <summary>
        /// Sets <paramref name="vehicle"/>'s target; false (nothing changed) when <see cref="Check"/> refuses it — an unknown vehicle or
        /// body, an invalid site, or a site edit while DESCENT flies the site.
        /// </summary>
        bool SetTarget(VehicleId vehicle, PlanTarget target);

        /// <summary>Clears <paramref name="vehicle"/>'s target; false for an unknown vehicle.</summary>
        bool ClearTarget(VehicleId vehicle);

        /// <summary>Why <see cref="SetTarget"/> would refuse <paramref name="target"/> for <paramref name="vehicle"/>; None when it would accept it.</summary>
        TargetEditRefusal Check(VehicleId vehicle, PlanTarget target);
    }
}
