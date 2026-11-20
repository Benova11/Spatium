using System;

namespace Spatium.Services.Input
{
    /// <summary>Modifier keys held in the assembly hall (<c>Ctrl</c> is <c>Cmd</c> on macOS).</summary>
    [Flags]
    public enum AssemblyModifiers
    {
        None = 0,

        /// <summary><c>Shift</c>: place and keep the ghost; with the wheel, move along the stack.</summary>
        Shift = 1 << 0,

        /// <summary><c>Ctrl</c> / <c>Cmd</c>.</summary>
        Control = 1 << 1,

        /// <summary><c>Alt</c> / <c>Option</c>: this part only (break out of symmetry); fast zoom.</summary>
        Alt = 1 << 2,

        /// <summary><c>Caps Lock</c> held: fine rotation steps (15°).</summary>
        Fine = 1 << 3,
    }
}
