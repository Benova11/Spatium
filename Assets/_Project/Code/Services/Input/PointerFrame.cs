using UnityEngine;

namespace Spatium.Services.Input
{
    /// <summary>The pointer for one frame: position, the primary button and the wheel, in screen pixels from the bottom-left.</summary>
    public readonly struct PointerFrame
    {
        public PointerFrame(Vector2 position, bool primaryPressed, bool primaryReleased, bool primaryHeld, bool doubleClick, float scrollNotches)
        {
            Position = position;
            PrimaryPressed = primaryPressed;
            PrimaryReleased = primaryReleased;
            PrimaryHeld = primaryHeld;
            DoubleClick = doubleClick;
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

        /// <summary>The left button's second press of a double-click came this frame.</summary>
        public bool DoubleClick { get; }

        /// <summary>Wheel notches this frame, positive away from the user.</summary>
        public float ScrollNotches { get; }
    }
}
