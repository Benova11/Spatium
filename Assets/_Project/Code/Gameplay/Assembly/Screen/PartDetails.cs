using System;
using System.Collections.Generic;
using Spatium.Core.Structure;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// What the part panel shows for one part (vehicle-assembly UX §10, <c>selection.*</c>): identity, mass and size, its
    /// engine and decoupler figures, resources, joint limits, and — for a placed part — its place in the design (root, stage,
    /// symmetry) and tweakables. Immutable; SI.
    /// </summary>
    public sealed class PartDetails
    {
        public PartDetails(string partId, string name, string category, int instanceId, bool isRoot, bool isLoose, int stageIndex, int symmetryCount,
            double dryMass, double wetMass, double length, double diameter, IReadOnlyList<double> nodeDiameters, PartEngineFigures engine,
            double decouplerImpulse, IReadOnlyList<PartResourceRow> resources, StructuralLimits limits, bool isMissing)
        {
            PartId = partId;
            Name = name;
            Category = category;
            InstanceId = instanceId;
            IsRoot = isRoot;
            IsLoose = isLoose;
            StageIndex = stageIndex;
            SymmetryCount = symmetryCount;
            DryMass = dryMass;
            WetMass = wetMass;
            Length = length;
            Diameter = diameter;
            NodeDiameters = nodeDiameters ?? Array.Empty<double>();
            Engine = engine;
            DecouplerImpulse = decouplerImpulse;
            Resources = resources ?? Array.Empty<PartResourceRow>();
            Limits = limits;
            IsMissing = isMissing;
        }

        public string PartId { get; }
        public string Name { get; }
        public string Category { get; }

        /// <summary>The placed part's instance; −1 for a catalogue card (read-only).</summary>
        public int InstanceId { get; }

        public bool IsPlaced => InstanceId >= 0;
        public bool IsRoot { get; }

        /// <summary>The part lies loose on the floor (not connected to the vehicle).</summary>
        public bool IsLoose { get; }

        /// <summary>The stage that fires it (S1 = 0); −1 when none.</summary>
        public int StageIndex { get; }

        /// <summary>Parts in its symmetry set (1 when none).</summary>
        public int SymmetryCount { get; }

        /// <summary>kg.</summary>
        public double DryMass { get; }

        /// <summary>kg, with the tanks as loaded.</summary>
        public double WetMass { get; }

        /// <summary>m.</summary>
        public double Length { get; }

        /// <summary>Envelope diameter, m.</summary>
        public double Diameter { get; }

        /// <summary>Distinct stack-node diameters, largest first, m.</summary>
        public IReadOnlyList<double> NodeDiameters { get; }

        /// <summary>Engine figures; <see cref="PartEngineFigures.None"/> for a part without an engine.</summary>
        public PartEngineFigures Engine { get; }

        /// <summary>Separation impulse, N·s; 0 for a part without a decoupler.</summary>
        public double DecouplerImpulse { get; }

        public IReadOnlyList<PartResourceRow> Resources { get; }

        /// <summary>Joint failure limits.</summary>
        public StructuralLimits Limits { get; }

        /// <summary>The part's definition no longer exists (a grey placeholder).</summary>
        public bool IsMissing { get; }
    }
}
