using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// The one place Core's entry numbers become plasma light (pure; settings in <see cref="EntryEffectsSettings"/>): the shock layer's
    /// luminance follows the stagnation heat flux above its onset (not speed alone — a fast vehicle in thin air glows faintly), its
    /// colour the air density (violet-pink high and thin, orange-white low and dense), the wake's length the air speed and density.
    /// </summary>
    public sealed class PlasmaModel
    {
        readonly EntryEffectsSettings _settings;

        public PlasmaModel(EntryEffectsSettings settings)
        {
            _settings = settings;
        }

        public EntryGlow Glow(double stagnationFlux, double density)
        {
            float flux = (float)stagnationFlux;
            if (!(flux > _settings.FluxOnset))
            {
                return default;
            }

            // A soft start over the first doublings above the onset, then linear in the flux.
            float above = (flux - _settings.FluxOnset) / Mathf.Max(1f, _settings.FluxReference);
            float start = Mathf.Clamp01((flux / _settings.FluxOnset - 1f) / Mathf.Max(0.1f, _settings.OnsetSoftness));
            float shock = _settings.ShockLuminance * above * start * start;
            float dense = Dense(density);
            Color colour = Color.Lerp(_settings.ShockThin, _settings.ShockDense, dense);
            Color wake = Color.Lerp(_settings.ShockThin, _settings.WakeColour, Mathf.Clamp01(_settings.WakeThinTint + dense));
            return new EntryGlow(shock, colour, shock * _settings.WakeFraction, wake);
        }

        /// <summary>The luminous wake's length, m: the air speed times how long the gas glows, longer in thin air, at least the vehicle's size.</summary>
        public float WakeLength(double airSpeed, double density, float vehicleRadius)
        {
            float length = (float)airSpeed * _settings.WakeSeconds * (1f + _settings.WakeThinStretch * (1f - Dense(density)));
            return Mathf.Clamp(length, _settings.WakeMinRadii * vehicleRadius, _settings.WakeMaxLength);
        }

        /// <summary>0 (thin, high) … 1 (dense, low): the colour's place between the two, logarithmic in density.</summary>
        public float Dense(double density)
        {
            if (!(density > 0))
            {
                return 0f;
            }

            double decades = System.Math.Log10(density / _settings.ColourDensity);
            return Mathf.Clamp01((float)(0.5 + 0.5 * decades));
        }
    }
}
