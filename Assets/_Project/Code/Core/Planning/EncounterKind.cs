namespace Spatium.Core.Planning
{
    /// <summary>What a path does at its target (UX §12 <c>encounter.kind</c>).</summary>
    public enum EncounterKind
    {
        /// <summary>Nothing to report (no target and no SOI entry; or the path never comes near).</summary>
        None = 0,

        /// <summary>The path enters the body's sphere of influence (and leaves it, or ends inside it other than on the ground).</summary>
        SphereOfInfluence = 1,

        /// <summary>No SOI entry: the closest approach to the target is the read-out.</summary>
        ClosestApproach = 2,

        /// <summary>The path enters the body's region and ends on its terrain.</summary>
        Impact = 3,
    }
}
