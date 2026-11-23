using System;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;

namespace Spatium.Gameplay.Flow
{
    /// <summary>Where a flight was launched from (what <c>Revert to assembly</c> is offered for).</summary>
    public enum LaunchOrigin
    {
        /// <summary>A stock vehicle flown from the entry screen.</summary>
        Stock = 0,

        /// <summary>A design launched from the assembly hall.</summary>
        Hall = 1,
    }

    /// <summary>
    /// What a sandbox session flies, passed through the game flow as plain data (immutable): the vehicle's blueprint, its
    /// ascent program (a stock vehicle's own, or a design's thrust-to-weight to derive one from), the launch site, and where
    /// <c>Revert to assembly</c> goes — the "as launched" design for a launch from the hall, a copy of the stock vehicle for a
    /// stock flight. <c>Revert to launch</c> restarts the sandbox with the same request. The pad the vehicle stands on follows
    /// from the vehicle itself (<c>ILaunchFacilitySelection</c>: one rule for stock vehicles and designs). A mission flight (the entry
    /// screen's <c>FLY TO THE MOON AND BACK</c>) names the body the vehicle is targeted at on the pad. A session <b>from a save</b> (S6 T6b,
    /// the entry screen's CONTINUE and LOAD…) names the save it loads before its first frame (<see cref="ResumeSlotId"/>); the save's launch
    /// section then makes the loaded flight's launch the session's request (<see cref="ISessionRequestUpdate"/>).
    /// </summary>
    public sealed class SessionRequest
    {
        public SessionRequest(VehicleBlueprint vehicle, VehicleAscentProgram ascentProgram, AssemblyRequest returnToAssembly, string launchSiteId,
            BodyId target = default)
            : this(vehicle, ascentProgram, returnToAssembly, launchSiteId, target, OriginOf(returnToAssembly), string.Empty)
        {
        }

        SessionRequest(VehicleBlueprint vehicle, VehicleAscentProgram ascentProgram, AssemblyRequest returnToAssembly, string launchSiteId, BodyId target,
            LaunchOrigin origin, string resumeSlotId)
        {
            Target = target;
            Vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
            AscentProgram = ascentProgram ?? VehicleAscentProgram.Defaults;
            ReturnToAssembly = returnToAssembly ?? throw new ArgumentNullException(nameof(returnToAssembly));
            LaunchSiteId = launchSiteId ?? string.Empty;
            Origin = origin;
            ResumeSlotId = resumeSlotId ?? string.Empty;
        }

        /// <summary>The vehicle to stand on the pad.</summary>
        public VehicleBlueprint Vehicle { get; }

        /// <summary>The vehicle's ascent program (read by <c>IAscentProgramSource</c>).</summary>
        public VehicleAscentProgram AscentProgram { get; }

        /// <summary>What the hall opens on <c>Revert to assembly</c>.</summary>
        public AssemblyRequest ReturnToAssembly { get; }

        /// <summary>The body the vehicle starts targeted at (a mission flight); <see cref="BodyId.None"/> for none.</summary>
        public BodyId Target { get; }

        /// <summary>The launch site's id (the place on the body); empty for the universe's default site, the only one so far.</summary>
        public string LaunchSiteId { get; }

        /// <summary>Where the flight was launched from (a design from the hall offers <c>Revert to assembly</c>).</summary>
        public LaunchOrigin Origin { get; }

        /// <summary>The save this session loads before its first frame; empty for a session that starts on the pad.</summary>
        public string ResumeSlotId { get; }

        /// <summary>True for a session from a save.</summary>
        public bool Resumes => ResumeSlotId.Length > 0;

        /// <summary>This request, loading <paramref name="slotId"/> before the first frame (the vehicle here stands on the pad until then).</summary>
        public SessionRequest Resuming(string slotId) =>
            new SessionRequest(Vehicle, AscentProgram, ReturnToAssembly, LaunchSiteId, Target, Origin, slotId);

        /// <summary>A launch as a save's launch section records it (<paramref name="origin"/> kept across the reload).</summary>
        public static SessionRequest Launched(VehicleBlueprint vehicle, VehicleAscentProgram ascentProgram, AssemblyRequest returnToAssembly,
            string launchSiteId, BodyId target, LaunchOrigin origin) =>
            new SessionRequest(vehicle, ascentProgram, returnToAssembly, launchSiteId, target, origin, string.Empty);

        static LaunchOrigin OriginOf(AssemblyRequest returnToAssembly) =>
            returnToAssembly?.Kind == AssemblyOpenKind.Design ? LaunchOrigin.Hall : LaunchOrigin.Stock;
    }
}
