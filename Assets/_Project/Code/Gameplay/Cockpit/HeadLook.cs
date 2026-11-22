using System;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>The head look's limits and field-of-view range, degrees (from <see cref="CockpitSettings"/>).</summary>
    public readonly struct HeadLookLimits
    {
        public HeadLookLimits(float yawLimit, float pitchDown, float pitchUp, float minFieldOfView, float maxFieldOfView, float defaultFieldOfView)
        {
            YawLimit = yawLimit;
            PitchDown = pitchDown;
            PitchUp = pitchUp;
            MinFieldOfView = minFieldOfView;
            MaxFieldOfView = maxFieldOfView;
            DefaultFieldOfView = Math.Min(maxFieldOfView, Math.Max(minFieldOfView, defaultFieldOfView));
        }

        public float YawLimit { get; }
        public float PitchDown { get; }
        public float PitchUp { get; }
        public float MinFieldOfView { get; }
        public float MaxFieldOfView { get; }
        public float DefaultFieldOfView { get; }
    }

    /// <summary>
    /// The commander's head in the seat (return UX §11.1), pure: yaw and pitch from the seat's forward within the limits (yaw ±limit,
    /// pitch −down…+up), where the drag leaves them; recentre; the field of view zoomed by the wheel within its range. And the g-load
    /// vibration's size and its deterministic wobble (no randomness: a sum of incommensurate sines bounded by the amplitude).
    /// Degrees throughout; positive yaw looks right, positive pitch looks up.
    /// </summary>
    public sealed class HeadLook
    {
        readonly HeadLookLimits _limits;

        public HeadLook(HeadLookLimits limits)
        {
            _limits = limits;
            FieldOfView = limits.DefaultFieldOfView;
        }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float FieldOfView { get; private set; }

        /// <summary>Turns the head by the given angles, clamped to the limits (it stays where it is left).</summary>
        public void Turn(float yawDegrees, float pitchDegrees)
        {
            Yaw = Clamp(Yaw + yawDegrees, -_limits.YawLimit, _limits.YawLimit);
            Pitch = Clamp(Pitch + pitchDegrees, -_limits.PitchDown, _limits.PitchUp);
        }

        /// <summary>Back to the seat's forward (<c>Backspace</c>); the field of view is kept.</summary>
        public void Recentre()
        {
            Yaw = 0f;
            Pitch = 0f;
        }

        /// <summary>The wheel: a notch towards the panel (positive) narrows the field of view by <paramref name="degreesPerNotch"/>.</summary>
        public void Zoom(float notches, float degreesPerNotch)
        {
            FieldOfView = Clamp(FieldOfView - notches * degreesPerNotch, _limits.MinFieldOfView, _limits.MaxFieldOfView);
        }

        /// <summary>
        /// The vibration's angle, degrees: full at <paramref name="fullG"/> above 1 g felt or at <paramref name="fullDynamicPressure"/>,
        /// whichever is larger, never above <paramref name="maxDegrees"/>; none with reduce motion or when the inputs are unknown.
        /// </summary>
        public static float ShakeAmplitude(double feltG, double dynamicPressure, float maxDegrees, float fullG, float fullDynamicPressure, bool reduceMotion)
        {
            if (reduceMotion)
            {
                return 0f;
            }

            double fromG = double.IsNaN(feltG) || fullG <= 0 ? 0 : (feltG - 1.0) / fullG;
            double fromQ = double.IsNaN(dynamicPressure) || fullDynamicPressure <= 0 ? 0 : dynamicPressure / fullDynamicPressure;
            double level = Math.Min(1.0, Math.Max(0.0, Math.Max(fromG, fromQ)));
            return (float)(level * maxDegrees);
        }

        /// <summary>The wobble at <paramref name="time"/> (s) for an amplitude (degrees) and main frequency (Hz); |yaw|, |pitch| ≤ amplitude.</summary>
        public static void Shake(double time, float amplitude, float frequency, out float yaw, out float pitch)
        {
            double w = 2.0 * Math.PI * frequency * time;
            yaw = (float)(amplitude * (0.6 * Math.Sin(w) + 0.4 * Math.Sin(1.73 * w + 1.1)));
            pitch = (float)(amplitude * (0.6 * Math.Sin(1.31 * w + 0.4) + 0.4 * Math.Sin(2.17 * w + 2.3)));
        }

        static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
    }
}
