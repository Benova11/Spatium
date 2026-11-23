using Spatium.Core.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>What a vehicle's entry plasma looks like this frame (presentation values from Core's read-outs; nits, linear colour).</summary>
    public readonly struct EntryGlow
    {
        public EntryGlow(float shockLuminance, Color shockColour, float wakeLuminance, Color wakeColour)
        {
            ShockLuminance = shockLuminance;
            ShockColour = shockColour;
            WakeLuminance = wakeLuminance;
            WakeColour = wakeColour;
        }

        /// <summary>The shock layer's luminance on the shield side, nits (0: no glow).</summary>
        public float ShockLuminance { get; }

        /// <summary>The shock layer's colour (linear, unit luminance-ish).</summary>
        public Color ShockColour { get; }

        /// <summary>The wake's luminance beside the capsule, nits — what the windows see.</summary>
        public float WakeLuminance { get; }

        public Color WakeColour { get; }

        public bool Glowing => ShockLuminance > 0f;
    }

    /// <summary>The entry plasma of the vehicles drawn this frame, read-only (the cockpit's window light and the camera's exposure read it).</summary>
    public interface IEntryGlow
    {
        /// <summary>The glow of <paramref name="vehicle"/>; false when it does not glow (or is not drawn).</summary>
        bool TryGet(VehicleId vehicle, out EntryGlow glow);

        /// <summary>The brightest shock layer drawn this frame, nits (0 when nothing glows).</summary>
        float BrightestShock { get; }
    }
}
