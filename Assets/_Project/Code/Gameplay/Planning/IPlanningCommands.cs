using Spatium.Core.Bodies;
using Spatium.Core.Planning;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// Every planning action (planning UX §2–§3) as a command on the active vehicle, so the map's pointer and keys, the node
    /// panel, scripted captures and later programs drive the plan the same way. Edits go through Core's
    /// <see cref="IFlightPlanEditor"/> and <see cref="ITargetEditor"/>; they work while paused.
    /// </summary>
    public interface IPlanningCommands
    {
        /// <summary>Targets <paramref name="body"/> (UX §2.1 step 2); false when refused.</summary>
        bool SetTarget(BodyId body);

        /// <summary>Targets the landing site at (<paramref name="latitude"/>, <paramref name="longitude"/>) rad on <paramref name="body"/> (UX §7.4).</summary>
        bool SetSiteTarget(BodyId body, double latitude, double longitude);

        /// <summary>Why <see cref="SetSiteTarget"/> would refuse that site for the active vehicle (None when it would accept it).</summary>
        Spatium.Core.Planning.TargetEditRefusal SiteTargetRefusal(BodyId body, double latitude, double longitude);

        /// <summary>Clears the target (UX §2.1 step 3).</summary>
        bool ClearTarget();

        /// <summary><c>Y</c>: clears the target when it is <paramref name="body"/>, else targets it.</summary>
        bool ToggleTarget(BodyId body);

        /// <summary>Adds a zero node at <paramref name="time"/> and selects it (UX §3.1).</summary>
        PlanEditResult AddNode(double time);

        /// <summary>Selects node <paramref name="nodeId"/> (0 clears the selection).</summary>
        void SelectNode(int nodeId);

        /// <summary>Selects the next (+1) or previous (−1) node in time order, wrapping (<c>[&lt;] [&gt;]</c>).</summary>
        void SelectAdjacentNode(int direction);

        /// <summary>Sets a node's (prograde, normal, radial) Δv, m/s (numeric entry, rate drag).</summary>
        PlanEditResult SetComponents(int nodeId, double prograde, double normal, double radial);

        /// <summary>Adds to a node's components, m/s (wheel, keys).</summary>
        PlanEditResult Nudge(int nodeId, double prograde, double normal, double radial);

        /// <summary>Moves a node to <paramref name="time"/> (clamped by Core).</summary>
        PlanEditResult MoveNode(int nodeId, double time);

        /// <summary>Moves a node by <paramref name="seconds"/> (<c>[</c> / <c>]</c>).</summary>
        PlanEditResult ShiftNode(int nodeId, double seconds);

        /// <summary>Moves a node by whole orbits (<c>-</c> / <c>=</c>); refused on an open path.</summary>
        PlanEditResult ShiftOrbits(int nodeId, int orbits);

        /// <summary>Deletes a node (<c>Del</c>).</summary>
        PlanEditResult DeleteNode(int nodeId);

        /// <summary>Zeroes a node (<c>[Reset]</c>; UX §14.6: no undo stack).</summary>
        PlanEditResult ResetNode(int nodeId);

        /// <summary>A gizmo handle or node is held: the read model predicts at dragging precision until <see cref="EndDrag"/>.</summary>
        void BeginDrag();

        /// <summary>Released: one fine prediction follows.</summary>
        void EndDrag();

        /// <summary>Starts moving node <paramref name="nodeId"/> along the path (also a drag).</summary>
        void BeginMove(int nodeId);

        /// <summary>Warps to the next event (<c>;</c>, UX §3.6); false when there is none.</summary>
        bool WarpToNextEvent();
    }
}
