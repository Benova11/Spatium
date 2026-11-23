using UnityEngine;

namespace Spatium.Gameplay.Entry
{
    /// <summary>
    /// The one place Core's entry numbers become plasma light (pure; settings in <see cref="EntryEffectsSettings"/>), from the two parts
    /// of the stagnation flux (S5 T9 read-outs):
    /// <list type="bullet">
    /// <item>the <b>shock layer</b> radiates — its brightness follows the <b>radiative</b> flux (the hot gas between the bow shock and the
    /// shield, peaking earlier and higher than the convective), its colour running toward blue-white with the radiative share; plus a
    /// faint convective glow so the first heating shows before the gas radiates;</item>
    /// <item>the <b>wake</b> and the ablation trail follow the <b>convective</b> flux (the ablation products the wall heating releases),
    /// orange with sodium and carbon, its colour violet-pink high and thin, orange-white low and dense;</item>
    /// <item>the wake's length follows the air speed and density.</item>
    /// </list>
    /// Nothing glows below the onset (total flux).
    /// </summary>
    public sealed class PlasmaModel
    {
        readonly EntryEffectsSettings _settings;

        public PlasmaModel(EntryEffectsSettings settings)
        {
            _settings = settings;
        }

        public EntryGlow Glow(double convectiveFlux, double radiativeFlux, double density)
        {
            float convective = Mathf.Max(0f, (float)convectiveFlux);
            float radiative = Mathf.Max(0f, (float)radiativeFlux);
            float total = convective + radiative;
            if (!(total > _settings.FluxOnset))
            {
                return default;
            }

            // A soft start over the first multiples of the onset, then linear in each flux.
            float start = Mathf.Clamp01((total / _settings.FluxOnset - 1f) / Mathf.Max(0.1f, _settings.OnsetSoftness));
            start *= start;
            float dense = Dense(density);
            float shockFromRadiative = _settings.ShockLuminance * radiative / Mathf.Max(1f, _settings.RadiativeReference);
            float shockFromConvective = _settings.ShockConvectiveLuminance * convective / Mathf.Max(1f, _settings.FluxReference);
            float shock = start * (shockFromRadiative + shockFromConvective);
            float radiativeShare = shock > 0f ? start * shockFromRadiative / shock : 0f;
            Color gas = Color.Lerp(_settings.ShockThin, _settings.ShockDense, dense);
            Color colour = Color.Lerp(gas, _settings.ShockRadiative, radiativeShare);
            float wake = start * _settings.WakeLuminance * convective / Mathf.Max(1f, _settings.FluxReference);
            Color wakeColour = Color.Lerp(_settings.ShockThin, _settings.WakeColour, Mathf.Clamp01(_settings.WakeThinTint + dense));
            return new EntryGlow(shock, colour, wake, wakeColour);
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
