namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One placement as the hall's click would commit it (immutable): what is placed, where, with how many symmetry copies
    /// and how far rolled. The interaction builds one and hands the same value to the ghost's preview
    /// (<see cref="IPlacementPreview"/>) and to the commit (<see cref="IVehicleDesignEditor.Place"/>), so the preview is the
    /// committed edit. <see cref="IDesignOperations.Place"/> is the one place its kind is dispatched on.
    /// </summary>
    public readonly struct DesignPlacement
    {
        DesignPlacement(PlacementKind kind, string partId, int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry, int rollSteps)
        {
            Kind = kind;
            PartId = partId;
            SubAssemblyRoot = subAssemblyRoot;
            OwnNodeId = ownNodeId;
            Target = target;
            Symmetry = symmetry;
            RollSteps = rollSteps;
        }

        /// <summary><paramref name="partId"/> as the root of an empty hall.</summary>
        public static DesignPlacement Root(string partId) => new DesignPlacement(PlacementKind.Root, partId, -1, null, default, 1, 0);

        /// <summary><paramref name="partId"/> on the floor, loose.</summary>
        public static DesignPlacement Loose(string partId) => new DesignPlacement(PlacementKind.Loose, partId, -1, null, default, 1, 0);

        /// <summary><paramref name="partId"/> by its node <paramref name="ownNodeId"/> at <paramref name="target"/>, rolled <paramref name="rollSteps"/> roll steps.</summary>
        public static DesignPlacement Part(string partId, string ownNodeId, AttachTarget target, int symmetry, int rollSteps) =>
            new DesignPlacement(PlacementKind.Part, partId, -1, ownNodeId, target, symmetry, rollSteps);

        /// <summary>Engine <paramref name="partId"/> on every free position of <paramref name="target"/>'s engine ring, each rolled <paramref name="rollSteps"/>.</summary>
        public static DesignPlacement EngineCluster(string partId, AttachTarget target, int rollSteps) =>
            new DesignPlacement(PlacementKind.EngineCluster, partId, -1, null, target, 1, rollSteps);

        /// <summary>The sub-assembly topped by <paramref name="subAssemblyRoot"/> by its node <paramref name="ownNodeId"/> at <paramref name="target"/>.</summary>
        public static DesignPlacement SubAssembly(int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry, int rollSteps) =>
            new DesignPlacement(PlacementKind.SubAssembly, null, subAssemblyRoot, ownNodeId, target, symmetry, rollSteps);

        public PlacementKind Kind { get; }
        /// <summary>The catalogue part placed; null for <see cref="PlacementKind.SubAssembly"/>.</summary>
        public string PartId { get; }
        /// <summary>The placed sub-assembly's top instance; −1 for a catalogue part.</summary>
        public int SubAssemblyRoot { get; }
        /// <summary>The placed part's own node (null for root, loose and engine cluster: the cluster finds each engine's node).</summary>
        public string OwnNodeId { get; }
        /// <summary>The parent's node (for an engine cluster: the picked engine position of the mount).</summary>
        public AttachTarget Target { get; }
        /// <summary>Symmetry copies: 1, 2, 3, 4, 6 or 8.</summary>
        public int Symmetry { get; }
        /// <summary>Roll about the attachment axis, in <see cref="AssemblySettings.RollStep"/>s (any integer; wrapped to one turn).</summary>
        public int RollSteps { get; }
    }
}
