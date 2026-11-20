using System.Collections.Generic;
using Spatium.Core.Math;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A design's derived geometry (<see cref="IDesignGeometry"/>): every part's placement (parallel to
    /// <see cref="VehicleDesign.Parts"/>), every node, and the vehicle's extent. The datum is the vehicle's lowest point
    /// along +Z (the UX's height ruler zero: heights are <c>z − DatumZ</c>).
    /// </summary>
    public sealed class DesignGeometry
    {
        public DesignGeometry(IReadOnlyList<DerivedPlacement> placements, IReadOnlyList<DesignNode> nodes, double datumZ, double topZ, double maxDiameter)
        {
            Placements = placements;
            Nodes = nodes;
            DatumZ = datumZ;
            TopZ = topZ;
            MaxDiameter = maxDiameter;
        }

        /// <summary>Placements parallel to <see cref="VehicleDesign.Parts"/>.</summary>
        public IReadOnlyList<DerivedPlacement> Placements { get; }
        /// <summary>Every node of every part (connected parts first, in part order).</summary>
        public IReadOnlyList<DesignNode> Nodes { get; }
        /// <summary>Lowest point of the connected vehicle along +Z, m (0 when empty).</summary>
        public double DatumZ { get; }
        /// <summary>Highest point of the connected vehicle along +Z, m.</summary>
        public double TopZ { get; }
        /// <summary>Vehicle height, m: <see cref="TopZ"/> − <see cref="DatumZ"/>.</summary>
        public double Height => TopZ - DatumZ;
        /// <summary>Largest envelope diameter about the stack axis, m: 2 × max(part axis offset + part radius).</summary>
        public double MaxDiameter { get; }

        /// <summary>The placement of <paramref name="instanceId"/>; false if the design has no such part.</summary>
        public bool TryGetPlacement(int instanceId, out DerivedPlacement placement)
        {
            for (int i = 0; i < Placements.Count; i++)
            {
                if (Placements[i].InstanceId == instanceId)
                {
                    placement = Placements[i];
                    return true;
                }
            }

            placement = default;
            return false;
        }

        /// <summary>A vehicle-frame point's height above the datum, m.</summary>
        public double HeightOf(Vector3d point) => point.Z - DatumZ;
    }
}
