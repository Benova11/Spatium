using System;
using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Structure;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// An immutable part definition (spec §5): data, not code. The part frame has its origin at the centre of the
    /// bounding cylinder, whose axis is the part's +Z.
    /// </summary>
    public sealed class PartDefinition
    {
        public PartDefinition(
            string id,
            string name,
            double dryMass,
            double radius,
            double length,
            Vector3d centreOfMassOffset,
            IReadOnlyList<AttachNodeDefinition> attachNodes,
            IReadOnlyList<IPartModuleDefinition> modules,
            AeroCoefficients aero = null,
            StructuralLimits structure = null,
            PartThermal thermal = null)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A part needs an id.", nameof(id));
            if (!(dryMass > 0)) throw new ArgumentOutOfRangeException(nameof(dryMass), "A part has positive dry mass.");
            Id = id;
            Name = name;
            DryMass = dryMass;
            Radius = radius;
            Length = length;
            CentreOfMassOffset = centreOfMassOffset;
            AttachNodes = attachNodes ?? Array.Empty<AttachNodeDefinition>();
            Modules = modules ?? Array.Empty<IPartModuleDefinition>();
            Aero = aero ?? AeroCoefficients.Cylinder;
            Structure = structure ?? StructuralLimitRules.For(radius, length, Modules);
            Thermal = thermal ?? PartThermal.For(Modules);
        }

        public string Id { get; }
        public string Name { get; }

        /// <summary>Mass without resources, kg.</summary>
        public double DryMass { get; }

        /// <summary>Bounding-cylinder radius, m (mass properties model the dry part as this solid cylinder).</summary>
        public double Radius { get; }

        /// <summary>Bounding-cylinder length along the part's +Z, m.</summary>
        public double Length { get; }

        /// <summary>Centre of mass relative to the part origin, m, part frame (dry mass and resources sit here).</summary>
        public Vector3d CentreOfMassOffset { get; }

        public IReadOnlyList<AttachNodeDefinition> AttachNodes { get; }

        /// <summary>The part's modules; a part's runtime module states are parallel to this list.</summary>
        public IReadOnlyList<IPartModuleDefinition> Modules { get; }

        /// <summary>Aerodynamic coefficients (<see cref="AeroCoefficients.Cylinder"/> when none are authored).</summary>
        public AeroCoefficients Aero { get; }

        /// <summary>
        /// The radius the part adds to the stack's outline, m: its <see cref="Radius"/>, or 0 for a stowed appendage
        /// (<see cref="AeroCoefficients.IsStowed"/>: packed against its host, its deployed bounding cylinder says nothing about
        /// the stowed envelope). The one rule the air's shadowing (<c>StackShadowing</c>) and the hall's maximum diameter read.
        /// </summary>
        public double StackRadius => Aero.IsStowed ? 0 : Radius;

        /// <summary>Joint limits (derived from the part by <see cref="StructuralLimitRules.For"/> when none are authored).</summary>
        public StructuralLimits Structure { get; }

        /// <summary>Lumped thermal data (<see cref="PartThermal.For"/> when none are authored).</summary>
        public PartThermal Thermal { get; }

        /// <summary>The attach node with this id, if the part has one.</summary>
        public bool TryGetAttachNode(string nodeId, out AttachNodeDefinition node)
        {
            for (int i = 0; i < AttachNodes.Count; i++)
            {
                if (string.Equals(AttachNodes[i].Id, nodeId, StringComparison.Ordinal))
                {
                    node = AttachNodes[i];
                    return true;
                }
            }

            node = null;
            return false;
        }
    }
}
