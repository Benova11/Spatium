namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The planning tools' interaction state, read-only (ISP): which node is selected (UX §12 <c>plan.selected_node_id</c>) and
    /// whether a gizmo handle or a node is held — the read model predicts at <c>Dragging</c> precision meanwhile.
    /// </summary>
    public interface IPlanningSelection
    {
        /// <summary>The selected node's id; 0 when none.</summary>
        int SelectedNodeId { get; }

        /// <summary>A gizmo handle or a node is held (predict coarsely; fine again on release).</summary>
        bool IsDragging { get; }

        /// <summary>The node being moved in time by dragging it along the path; 0 when none.</summary>
        int MovingNodeId { get; }
    }
}
