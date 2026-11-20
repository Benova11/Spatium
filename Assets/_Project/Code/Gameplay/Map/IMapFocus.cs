using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map's focus (planning UX §8, flight-HUD UX §3.5): what the camera centres on and the <b>draw frame</b> — the body
    /// whose frame trajectories are drawn in (UX §3.3: the map's focused body; vehicle focus → its reference body).
    /// </summary>
    public interface IMapFocus
    {
        MapFocusKind Kind { get; }

        /// <summary>The draw frame's body.</summary>
        BodyId FrameBody { get; }

        /// <summary>The focused body (Target/Body focus); none otherwise.</summary>
        BodyId Body { get; }

        /// <summary>The focused node's id (Node focus); 0 otherwise.</summary>
        int NodeId { get; }

        /// <summary>The name the FOCUS read-out shows (a body or vehicle name, or <c>Node 1</c>).</summary>
        string Name { get; }

        /// <summary>The focus point relative to the root body at <paramref name="time"/>, m.</summary>
        Vector3d FocusInRoot(double time);

        /// <summary>Re-checks the focus against what exists (a deleted node or cleared target falls back to the vehicle).</summary>
        void Refresh();

        /// <summary><c>Tab</c>: the next item of the cycle (absent items skipped).</summary>
        void Next();

        /// <summary><c>`</c>: the previous item.</summary>
        void Previous();

        void FocusVehicle();

        void FocusBody(BodyId body);

        void FocusNode(int nodeId);
    }
}
