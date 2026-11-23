using Spatium.Gameplay.Entry;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// The entry plasma's light through the windows while the interior is shown (return UX §11.4): the seat's vehicle's wake glow — what
    /// the windows look at — as the interior's plasma light, its colour the wake's, a slow flicker (three sines at 0.7, 1.3 and 1.9 Hz:
    /// nothing at or above 2 Hz) and steady under reduce motion. Dark when the vehicle does not glow.
    /// </summary>
    public sealed class CockpitPlasmaLightPresenter : IFramePresenter
    {
        readonly ICockpitInterior _interior;
        readonly ICockpitSeat _seat;
        readonly IEntryGlow _glow;
        readonly EntryEffectsSettings _settings;
        readonly IViewPreferences _preferences;
        double _time;

        public CockpitPlasmaLightPresenter(ICockpitInterior interior, ICockpitSeat seat, IEntryGlow glow, EntryEffectsSettings settings,
            IViewPreferences preferences)
        {
            _interior = interior;
            _seat = seat;
            _glow = glow;
            _settings = settings;
            _preferences = preferences;
        }

        public void Present(float frameSeconds)
        {
            _time += frameSeconds;
            if (!_interior.Shown)
            {
                return;
            }

            if (!_seat.Available || !_glow.TryGet(_seat.Vehicle, out EntryGlow glow))
            {
                _interior.View.SetPlasmaLight(Color.black, 0f);
                return;
            }

            float flicker = 1f;
            if (!_preferences.ReduceMotion)
            {
                double w = 2.0 * System.Math.PI * _time;
                double wave = (System.Math.Sin(0.7 * w) + 0.6 * System.Math.Sin(1.3 * w + 1.1) + 0.4 * System.Math.Sin(1.9 * w + 2.3)) / 2.0;
                flicker = 1f + _settings.CockpitFlicker * (float)wave;
            }

            _interior.View.SetPlasmaLight(glow.WakeColour, glow.WakeLuminance * _settings.CockpitLumensPerNit * flicker);
        }
    }
}
