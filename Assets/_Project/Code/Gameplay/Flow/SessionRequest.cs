using System;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// What a sandbox session flies, passed through the game flow as plain data (immutable): the vehicle's blueprint, its
    /// ascent program (a stock vehicle's own, or a design's thrust-to-weight to derive one from), the launch site, and where
    /// <c>Revert to assembly</c> goes — the "as launched" design for a launch from the hall, a copy of the stock vehicle for a
    /// stock flight. <c>Revert to launch</c> restarts the sandbox with the same request. The pad the vehicle stands on follows
    /// from the vehicle itself (<c>ILaunchFacilitySelection</c>: one rule for stock vehicles and designs).
    /// </summary>
    public sealed class SessionRequest
    {
        public SessionRequest(VehicleBlueprint vehicle, VehicleAscentProgram ascentProgram, AssemblyRequest returnToAssembly, string launchSiteId)
        {
            Vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
            AscentProgram = ascentProgram ?? VehicleAscentProgram.Defaults;
            ReturnToAssembly = returnToAssembly ?? throw new ArgumentNullException(nameof(returnToAssembly));
            LaunchSiteId = launchSiteId ?? string.Empty;
        }

        /// <summary>The vehicle to stand on the pad.</summary>
        public VehicleBlueprint Vehicle { get; }

        /// <summary>The vehicle's ascent program (read by <c>IAscentProgramSource</c>).</summary>
        public VehicleAscentProgram AscentProgram { get; }

        /// <summary>What the hall opens on <c>Revert to assembly</c>.</summary>
        public AssemblyRequest ReturnToAssembly { get; }

        /// <summary>The launch site's id (the place on the body); empty for the universe's default site, the only one so far.</summary>
        public string LaunchSiteId { get; }
    }
}
