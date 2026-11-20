namespace Spatium.Core.Assembly
{
    /// <summary>
    /// What an attach node is for, from its id (the art's <c>node_&lt;kind&gt;_*</c> naming; <see cref="NodeKindTable"/>
    /// is the one table that reads it).
    /// </summary>
    public enum NodeKind
    {
        /// <summary>An id no rule knows: nothing attaches by it.</summary>
        Other = 0,
        /// <summary><c>stack_top</c> / <c>stack_bottom</c>: end to end along the stack, diameters must match.</summary>
        Stack = 1,
        /// <summary><c>radial_&lt;n&gt;</c>: a hard point on a side (legs, wings, strap-on decouplers).</summary>
        Radial = 2,
        /// <summary><c>engine_&lt;n&gt;</c>: an engine position of a mount.</summary>
        Engine = 3,
    }
}
