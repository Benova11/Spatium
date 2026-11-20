using UnityEngine;

namespace Spatium.Services.Input
{
    /// <summary>The assembly hall's pointer and key intents for one frame, as plain values (vehicle-assembly UX spec §5).</summary>
    public readonly struct AssemblyInputFrame
    {
        public AssemblyInputFrame(AssemblyAction pressed, AssemblyPointerFrame pointer, AssemblyModifiers modifiers, float heightAxis)
        {
            Pressed = pressed;
            Pointer = pointer;
            Modifiers = modifiers;
            HeightAxis = heightAxis;
        }

        /// <summary>The key actions pressed this frame.</summary>
        public AssemblyAction Pressed { get; }

        /// <summary>The pointer this frame.</summary>
        public AssemblyPointerFrame Pointer { get; }

        /// <summary>Modifiers held this frame.</summary>
        public AssemblyModifiers Modifiers { get; }

        /// <summary>−1 … +1: camera down / up the stack held (<c>PgDn</c> / <c>PgUp</c>).</summary>
        public float HeightAxis { get; }

        /// <summary>True when <paramref name="action"/> was pressed this frame.</summary>
        public bool WasPressed(AssemblyAction action) => (Pressed & action) != 0;

        /// <summary>The frame with no input at all (a disabled map, a test).</summary>
        public static AssemblyInputFrame Idle(Vector2 pointerPosition) =>
            new AssemblyInputFrame(AssemblyAction.None, AssemblyPointerFrame.Idle(pointerPosition), default, 0f);
    }
}
