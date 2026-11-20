namespace Spatium.Core.Structure
{
    /// <summary>
    /// The internal load one connection (a part's link to its parent in the part tree) carries in a step, as the
    /// structural model computed it, and how close it is to failing. Components are taken at the connection point along
    /// the connection axis (from the parent side into the child side). <see cref="Utilisation"/> is the largest
    /// load-over-limit among the components (limits are failure loads); that component is <see cref="Governing"/>.
    /// <see cref="DesignLimitUtilisation"/> is the same against the design limit. Plain value; no allocation.
    /// </summary>
    public readonly struct ConnectionLoad
    {
        public ConnectionLoad(
            int parentPartInstanceId,
            string parentName,
            int childPartInstanceId,
            string childName,
            double axial,
            double shear,
            double bending,
            double torsion,
            LoadComponent governing,
            double load,
            double limit)
        {
            ParentPartInstanceId = parentPartInstanceId;
            ParentName = parentName;
            ChildPartInstanceId = childPartInstanceId;
            ChildName = childName;
            Axial = axial;
            Shear = shear;
            Bending = bending;
            Torsion = torsion;
            Governing = governing;
            Load = load;
            Limit = limit;
        }

        /// <summary>Instance id of the part on the parent side.</summary>
        public int ParentPartInstanceId { get; }

        /// <summary>Display name of the parent part's definition.</summary>
        public string ParentName { get; }

        /// <summary>Instance id of the part on the child side (the connection is this part's link to its parent).</summary>
        public int ChildPartInstanceId { get; }

        /// <summary>Display name of the child part's definition.</summary>
        public string ChildName { get; }

        /// <summary>Axial force, N: <b>positive in compression</b> (the sides pushed together), negative in tension.</summary>
        public double Axial { get; }

        /// <summary>Shear force across the axis (magnitude), N.</summary>
        public double Shear { get; }

        /// <summary>Bending moment about an axis across the connection (magnitude), N·m.</summary>
        public double Bending { get; }

        /// <summary>Torsion about the connection axis (magnitude), N·m.</summary>
        public double Torsion { get; }

        /// <summary>The component closest to its limit.</summary>
        public LoadComponent Governing { get; }

        /// <summary>The governing component's magnitude, N or N·m.</summary>
        public double Load { get; }

        /// <summary>The governing component's limit at this connection (the weaker of the two parts), N or N·m.</summary>
        public double Limit { get; }

        /// <summary>Load over limit of the governing component: 0 unloaded, 1 at the limit; above 1 the connection breaks.</summary>
        public double Utilisation => Limit > 0 ? Load / Limit : 0;

        /// <summary>
        /// Load over the design limit (failure / <see cref="StructuralLimitRules.UltimateFactor"/>, NASA-STD-5001B):
        /// <see cref="Utilisation"/> × 1.4. Above 1 the connection is past what it was designed to carry but not yet failing —
        /// what a structural caution keys off.
        /// </summary>
        public double DesignLimitUtilisation => Utilisation * StructuralLimitRules.UltimateFactor;
    }
}
