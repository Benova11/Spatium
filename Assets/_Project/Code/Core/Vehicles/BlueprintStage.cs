using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One stage of a blueprint: the part instances one activation fires (engines, decouplers, clamps), and its role label as the
    /// vehicle's author gave it (<c>BOOST</c>, <c>DESCENT</c> …; UX return-and-entry §6.3) — null to leave it to the default
    /// <see cref="IStageRoles"/> derives from the parts.
    /// </summary>
    public sealed class BlueprintStage
    {
        public BlueprintStage(IReadOnlyList<int> partInstanceIds, string role = null)
        {
            PartInstanceIds = partInstanceIds;
            Role = string.IsNullOrWhiteSpace(role) ? null : role.Trim().ToUpperInvariant();
        }

        public IReadOnlyList<int> PartInstanceIds { get; }

        /// <summary>The authored role label (upper case), or null for the default.</summary>
        public string Role { get; }
    }
}
