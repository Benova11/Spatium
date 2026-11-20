using System;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// What a sandbox session flies, passed through the game flow as plain data (immutable): the vehicle's blueprint, the
    /// launch site, and where <c>Revert to assembly</c> goes — the "as launched" design for a launch from the hall, a copy of
    /// the stock vehicle for a stock flight. <c>Revert to launch</c> restarts the sandbox with the same request.
    /// </summary>
    public sealed class SessionRequest
    {
        public SessionRequest(VehicleBlueprint vehicle, AssemblyRequest returnToAssembly, string launchSiteId)
        {
            Vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
            ReturnToAssembly = returnToAssembly ?? throw new ArgumentNullException(nameof(returnToAssembly));
            LaunchSiteId = launchSiteId ?? string.Empty;
        }

        /// <summary>The vehicle to stand on the pad.</summary>
        public VehicleBlueprint Vehicle { get; }

        /// <summary>What the hall opens on <c>Revert to assembly</c>.</summary>
        public AssemblyRequest ReturnToAssembly { get; }

        /// <summary>The launch site's id; empty for the universe's default site (the only one until pads are chosen per vehicle).</summary>
        public string LaunchSiteId { get; }
    }
}
