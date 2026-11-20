namespace Spatium.Core.Structure
{
    /// <summary>One component of the internal load a connection carries (ADR-0018), each with its own limit.</summary>
    public enum LoadComponent
    {
        /// <summary>No load computed (on rails, or a single-part vehicle).</summary>
        None,

        /// <summary>Axial force pushing the two sides together, N.</summary>
        Compression,

        /// <summary>Axial force pulling the two sides apart, N.</summary>
        Tension,

        /// <summary>Force across the connection axis, N.</summary>
        Shear,

        /// <summary>Moment about an axis across the connection, N·m.</summary>
        Bending,

        /// <summary>Moment about the connection axis, N·m.</summary>
        Torsion,
    }
}
