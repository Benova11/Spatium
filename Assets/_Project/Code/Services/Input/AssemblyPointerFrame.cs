using UnityEngine;

namespace Spatium.Services.Input
{
    /// <summary>The pointer in the assembly hall for one frame: position, buttons, drags and wheel, in screen pixels.</summary>
    public readonly struct AssemblyPointerFrame
    {
        public AssemblyPointerFrame(Vector2 position, bool primaryPressed, bool primaryReleased, bool primaryHeld, bool secondaryClicked,
            Vector2 panDelta, float scrollNotches)
        {
            Position = position;
            PrimaryPressed = primaryPressed;
            PrimaryReleased = primaryReleased;
            PrimaryHeld = primaryHeld;
            SecondaryClicked = secondaryClicked;
            PanDelta = panDelta;
            ScrollNotches = scrollNotches;
        }

        /// <summary>Pointer position, screen pixels from the bottom-left.</summary>
        public Vector2 Position { get; }

        /// <summary>The left button went down this frame.</summary>
        public bool PrimaryPressed { get; }

        /// <summary>The left button came up this frame.</summary>
        public bool PrimaryReleased { get; }

        /// <summary>The left button is down.</summary>
        public bool PrimaryHeld { get; }

        /// <summary>The right button came up this frame without having dragged: a click (cancel), not a camera orbit.</summary>
        public bool SecondaryClicked { get; }

        /// <summary>Pointer movement while panning (middle-drag or <c>Ctrl</c>+right-drag), pixels.</summary>
        public Vector2 PanDelta { get; }

        /// <summary>Wheel notches this frame, positive away from the user, whatever the modifiers.</summary>
        public float ScrollNotches { get; }

        /// <summary>A pointer that does nothing, resting at <paramref name="position"/>.</summary>
        public static AssemblyPointerFrame Idle(Vector2 position) =>
            new AssemblyPointerFrame(position, false, false, false, false, Vector2.zero, 0f);
    }
}
