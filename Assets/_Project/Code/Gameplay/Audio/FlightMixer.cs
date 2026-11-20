using Spatium.Services.Audio;
using UnityEngine;

namespace Spatium.Gameplay.Audio
{
    /// <inheritdoc cref="IFlightMixer"/>
    public sealed class FlightMixer : IFlightMixer
    {
        readonly FlightAudioSettings _settings;

        public FlightMixer(FlightAudioSettings settings)
        {
            _settings = settings;
        }

        public float EngineGain(float level, float air, float listenerDistance)
        {
            float loudness = Mathf.Sqrt(Mathf.Clamp01(level));
            // Inverse distance from the reference, clamped: close in it is the full level, far away it fades to a floor. No
            // propagation delay in v0 (a later feature).
            float distance = Mathf.Clamp(_settings.ReferenceDistance / Mathf.Max(listenerDistance, 0.01f), _settings.MinDistanceFactor, 1f);
            air = Mathf.Clamp01(air);
            float airborne = _settings.EngineAirGain * air * distance;
            float structural = _settings.EngineStructureGain * (1f - air) * _settings.StructureTransmission;
            return loudness * (airborne + structural);
        }

        public float EngineCutoff(float air)
        {
            // Interpolated in log-frequency: the ear hears octaves, so the sound closes in evenly as the air thins.
            // Full air is no filter at all (exactly the open value, not a rounding short of it).
            float t = Mathf.Clamp01(air);
            return t >= 1f
                ? AudioCue.OpenLowPassHz
                : Mathf.Exp(Mathf.Lerp(Mathf.Log(_settings.StructureCutoffHz), Mathf.Log(AudioCue.OpenLowPassHz), t));
        }

        public float EnginePitch(float level) => Mathf.Lerp(_settings.EnginePitchIdle, _settings.EnginePitchFull, Mathf.Clamp01(level));

        public float WindGain(double dynamicPressure)
        {
            // The aerodynamic roar follows q = ½ρv² (the read model's air data). A soft knee: x(1 + k)/(x + k) rises steeply from
            // silence, so the first kilopascals are heard, and eases into full level at the reference q (max-Q of an ascent).
            float x = Mathf.Clamp01((float)(dynamicPressure / _settings.WindFullDynamicPressure));
            float knee = Mathf.Max(_settings.WindKnee, 1e-4f);
            return _settings.WindGain * Mathf.Clamp01(x * (1f + knee) / (x + knee));
        }

        public float WindPitch(float windLevel) => Mathf.Lerp(_settings.WindPitchCalm, _settings.WindPitchFull, Mathf.Clamp01(windLevel));

        public float WorldBusTarget(bool mapOpen, double warpRate, double maxPhysicsWarpRate)
        {
            if (warpRate <= 0.0 || warpRate > maxPhysicsWarpRate)
            {
                return 0f;
            }

            return mapOpen ? _settings.MapWorldGain : 1f;
        }
    }
}
