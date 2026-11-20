namespace Spatium.Core.Assembly
{
    /// <summary>How two attached nodes face each other.</summary>
    public enum NodeFacing
    {
        /// <summary>End to end: the part's node points back at the parent's (a tank under a tank, an engine on a mount).</summary>
        Opposed = 0,
        /// <summary>
        /// On a shared plane: both nodes point the same way, the part standing on the parent's node plane and enclosing it
        /// (a fairing on the payload adapter's bottom plane, as on LV-1). A node holds one attachment of each facing.
        /// </summary>
        SharedPlane = 1,
    }
}
