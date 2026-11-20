using System.Collections.Generic;
using Spatium.Core.Assembly;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The hall's interaction state, read-only, for the UI (the ghost's preview line, the part panel, the tool strip) and the
    /// hall's own presenters (ghost, node markers). Poll <see cref="Revision"/> to know when it changed.
    /// </summary>
    public interface IAssemblyInteraction
    {
        /// <summary>True while a part or sub-assembly is on the cursor.</summary>
        bool IsHolding { get; }

        /// <summary>The held top part's definition id (null when nothing is held).</summary>
        string HeldPartId { get; }

        /// <summary>The held sub-assembly's top instance (a lifted or duplicated sub-assembly); −1 for a new part from the catalogue.</summary>
        int HeldInstanceId { get; }

        /// <summary>The held parts, posed relative to the held top part.</summary>
        IReadOnlyList<HeldPart> HeldParts { get; }

        /// <summary>The held top part's scene pose this frame.</summary>
        Vector3 GhostPosition { get; }

        /// <summary>The held top part's scene rotation this frame.</summary>
        Quaternion GhostRotation { get; }

        /// <summary>True when the ghost is snapped to a compatible node.</summary>
        bool IsSnapped { get; }

        /// <summary>The node the ghost is snapped to, or the incompatible node in reach (index into <see cref="Nodes"/>; −1 for none).</summary>
        int TargetNode { get; }

        /// <summary>The verdict at <see cref="TargetNode"/> (ok when snapped; the reason it is not, for an incompatible node in reach).</summary>
        AttachCheck TargetCheck { get; }

        /// <summary>True when <see cref="Preview"/> holds the snapped placement's preview.</summary>
        bool HasPreview { get; }

        /// <summary>What placing the ghost would change (mass, the affected stage's Δv and TWR), from Core.</summary>
        PlacementPreview Preview { get; }

        /// <summary>Symmetry count for the next placement: 1, 2, 3, 4, 6 or 8.</summary>
        int Symmetry { get; }

        /// <summary>Radial angle snap on (<c>C</c>).</summary>
        bool AngleSnap { get; }

        /// <summary>Free-node markers shown with nothing held (<c>F6</c>).</summary>
        bool NodesOverlay { get; }

        /// <summary>Every free node with its fit for the held part.</summary>
        IReadOnlyList<NodeCandidate> Nodes { get; }

        /// <summary>The last edit's result (refused edits carry the reason).</summary>
        EditResult LastEdit { get; }

        /// <summary>Increments whenever any of the above changes (the ghost's pose excepted).</summary>
        int Revision { get; }
    }
}
