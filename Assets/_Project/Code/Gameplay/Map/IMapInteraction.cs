using Spatium.Core.Bodies;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// What the map's planning interaction shows (planning UX §2.1, §3.1–3.2), in screen pixels from the bottom-left, read by
    /// the overlay: the selected node's gizmo, the hovered point on the path, the selected body's card. Commands for the card's
    /// buttons are on <see cref="SelectBody"/> / <see cref="ClearBodySelection"/>.
    /// </summary>
    public interface IMapInteraction
    {
        /// <summary>The gizmo is drawn (a node is selected, anchored and on screen, the map is open).</summary>
        bool GizmoVisible { get; }

        /// <summary>The selected node's id the gizmo edits.</summary>
        int GizmoNodeId { get; }

        /// <summary>The node's screen point.</summary>
        Vector2 GizmoCentre { get; }

        /// <summary>Handle <paramref name="handle"/>'s screen point (0 PRO, 1 RETRO, 2 NRM, 3 ANRM, 4 RAD+, 5 RAD−: the ball's marker order).</summary>
        Vector2 Handle(int handle);

        /// <summary>The handle held (rate drag), −1 when none.</summary>
        int ActiveHandle { get; }

        /// <summary>The handle under the pointer, −1 when none.</summary>
        int HoveredHandle { get; }

        /// <summary>Where the held handle is pulled to (it springs back on release).</summary>
        Vector2 ActiveHandlePull { get; }

        /// <summary>The end of the Δv arrow (log-scaled 24–96 px along the total Δv); equals the centre when the node is zero.</summary>
        Vector2 DeltaVArrowEnd { get; }

        /// <summary>The pointer is near a drawn path (the ghost dot and its card).</summary>
        bool HasHover { get; }

        Vector2 HoverScreen { get; }

        /// <summary>The hovered instant, s since J2000.</summary>
        double HoverTime { get; }

        /// <summary>Altitude above the hovered patch body's datum, m.</summary>
        double HoverAltitude { get; }

        /// <summary>Speed relative to the hovered patch body, m/s.</summary>
        double HoverSpeed { get; }

        /// <summary>The hovered patch body's name.</summary>
        string HoverBody { get; }

        /// <summary>A body is selected (its object card shows).</summary>
        bool HasSelectedBody { get; }

        BodyId SelectedBody { get; }

        Vector2 SelectedBodyScreen { get; }

        /// <summary>The selected body is on screen (its card shows beside it; off screen the card waits).</summary>
        bool SelectedBodyOnScreen { get; }

        /// <summary>Selects <paramref name="body"/> (the object card).</summary>
        void SelectBody(BodyId body);

        void ClearBodySelection();
    }
}
