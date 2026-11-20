using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Where symmetric placements go (the one home of the symmetry positions; <see cref="IDesignOperations"/> places parts there).
    /// </summary>
    public interface ISymmetryPlanner
    {
        /// <summary>
        /// The <paramref name="symmetry"/> positions for <paramref name="target"/>, the target itself first, into
        /// <paramref name="targets"/> (cleared first). Copy j of n sits at the picked radial node turned by j·360°/n about the
        /// parent's +Z; where the parent declares a radial node there (same height and direction within
        /// <see cref="AssemblySettings.NodeMatchTolerance"/>) the copy takes that node, else the picked node with that turn.
        /// Refused (<see cref="EditRefusal.InvalidSymmetry"/>, <see cref="EditRefusal.UnknownInstance"/>) with
        /// <see cref="EditRefusal.None"/> on success.
        /// </summary>
        EditRefusal Plan(VehicleDesign design, AttachTarget target, int symmetry, List<AttachTarget> targets);

        /// <summary>
        /// The engine positions of <paramref name="mountPartId"/> on the same ring as <paramref name="engineNodeId"/> (same
        /// distance from the mount's axis; the centre is its own ring), in the mount's node order, into
        /// <paramref name="nodeIds"/> (cleared first). False when <paramref name="engineNodeId"/> is not an engine position.
        /// </summary>
        bool EngineRing(string mountPartId, string engineNodeId, List<string> nodeIds);
    }
}
