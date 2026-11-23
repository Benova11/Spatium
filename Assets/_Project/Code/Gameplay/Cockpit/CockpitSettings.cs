using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>Panel lighting (return UX §11.4, <c>F4</c>): DAY, DIM, NIGHT (dark-adapted).</summary>
    public enum PanelLightMode
    {
        Day = 0,
        Dim = 1,
        Night = 2,
    }

    /// <summary>The HUD over the cockpit (return UX §11.3).</summary>
    public enum CockpitOverlay
    {
        /// <summary>Clock and warp, alert, hint, PROGRAM block, stage prompt; the rest is on the displays.</summary>
        Minimal = 0,
        Full = 1,
        None = 2,
    }

    /// <summary>A part that has a cockpit interior, and the interior prefab's address.</summary>
    [Serializable]
    public sealed class CockpitInteriorEntry
    {
        public string partId;
        public string address;
    }

    /// <summary>One panel-lighting mode's levels.</summary>
    [Serializable]
    public struct PanelLightLevel
    {
        [Tooltip("The displays' brightness, post-exposure (1 = a white page reads bright white; the one cheat, below).")]
        public float displayBrightness;

        [Tooltip("A lit lamp's brightness, post-exposure.")]
        public float lampBrightness;

        [Tooltip("Each cabin floodlight (over the couches), lumens (0 = off).")]
        public float floodLumens;

        [Tooltip("Each panel floodlight (under the hood), lumens (0 = off).")]
        public float panelFloodLumens;

        [Tooltip("The scene exposure's band while in the cockpit, EV100: the camera meters on the cabin, not the sunlit world outside.")]
        public float minExposure;

        public float maxExposure;
    }

    /// <summary>
    /// The cockpit's tunables, one home (rules §9; return UX §11): which parts have an interior, the head look's limits and field of
    /// view, the g-load vibration, panel lighting and the displays' readability floor.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Cockpit", fileName = "CockpitSettings")]
    public sealed class CockpitSettings : ScriptableObject
    {
        [Header("Interiors (a crewed part with an interior offers the COCKPIT view)")]
        [SerializeField] List<CockpitInteriorEntry> _interiors = new List<CockpitInteriorEntry>();

        [Header("Head look (return UX §11.1)")]
        [Tooltip("Head yaw either side of the seat's forward, degrees.")]
        [SerializeField] float _yawLimitDegrees = 120f;
        [Tooltip("Head pitch below the seat's forward, degrees.")]
        [SerializeField] float _pitchDownDegrees = 60f;
        [Tooltip("Head pitch above the seat's forward, degrees.")]
        [SerializeField] float _pitchUpDegrees = 70f;
        [SerializeField] float _defaultFieldOfView = 70f;
        [SerializeField] float _minFieldOfView = 40f;
        [SerializeField] float _maxFieldOfView = 90f;
        [Tooltip("Field of view per wheel notch, degrees (a notch towards the panel narrows it).")]
        [SerializeField] float _fieldOfViewPerNotch = 5f;
        [Tooltip("Near clip in the cockpit, m (the panel is half a metre from the eye).")]
        [SerializeField] float _nearClip = 0.03f;

        [Header("Motion (return UX §11.1: launch, max-Q, entry, splash)")]
        [Tooltip("The vibration's largest angle, degrees.")]
        [SerializeField] float _shakeMaxDegrees = 0.3f;
        [Tooltip("The vibration's main frequency, Hz.")]
        [SerializeField] float _shakeFrequency = 9f;
        [Tooltip("Felt acceleration above 1 g at which the vibration is full, g.")]
        [SerializeField] float _shakeFullG = 4f;
        [Tooltip("Dynamic pressure at which the vibration is full, Pa.")]
        [SerializeField] float _shakeFullDynamicPressure = 35000f;
        [Header("Panel lighting (return UX §11.4; F4 cycles DAY / DIM / NIGHT)")]
        // The one deliberate cheat (return UX §11.4): the displays and lamps glow at a set brightness on screen (HDRP emission with
        // exposure weight 0), not at a physical luminance, so the panel stays readable with the sunlit Earth in the window. It is tied
        // to exposure through the mode's band: the cockpit holds the scene exposure inside it, so the cabin around the displays keeps
        // its place; NIGHT dims the displays to a quarter and opens the exposure up (the window overexposes, as it would).
        // The cabin's daylight is the Sun and the planet through the windows and their one-bounce fill (CockpitDaylightPresenter); the
        // floods add the cabin's own lights; in NIGHT they are off. The readability floor: NIGHT's displays are half DAY's post-exposure
        // value — through the tonemapper's toe that reads as about a quarter of DAY's brightness (UX §11.4's 25 %), and stays legible
        // (a linear 0.25 fell into the toe and read near black in Earth's shadow).
        [SerializeField] PanelLightLevel _day = new PanelLightLevel
        {
            displayBrightness = 1f, lampBrightness = 1.6f, floodLumens = 900f, panelFloodLumens = 250f, minExposure = 11f, maxExposure = 13.5f,
        };

        [SerializeField] PanelLightLevel _dim = new PanelLightLevel
        {
            displayBrightness = 0.55f, lampBrightness = 0.9f, floodLumens = 500f, panelFloodLumens = 80f, minExposure = 8.5f, maxExposure = 13.5f,
        };

        [Tooltip("Dark-adapted: displays at a quarter of DAY's perceived brightness, floodlights off; the eye opens up and the window's world overexposes.")]
        [SerializeField] PanelLightLevel _night = new PanelLightLevel
        {
            displayBrightness = 0.5f, lampBrightness = 0.6f, floodLumens = 0f, panelFloodLumens = 0f, minExposure = 6f, maxExposure = 13.5f,
        };

        [Header("Daylight through the windows (one bounce)")]
        [Tooltip("The cabin's mean diffuse reflectance (off-white soft goods, grey panels): the share of the light coming in that the " +
                 "room gives back as fill.")]
        [SerializeField] float _cabinReflectance = 0.35f;
        [Tooltip("The window panes' transmittance.")]
        [SerializeField] float _windowTransmittance = 0.88f;
        [Tooltip("Low in an atmosphere the sky is a bright dome: its luminance as a fraction of the sunlight over π, fading out by the dome's top (m).")]
        [SerializeField] float _skyDomeFraction = 0.1f;
        [SerializeField] float _skyDomeTop = 40000f;
        [Tooltip("While the cabin is on screen the Sun's first two shadow cascades end this far from the eye, m: the window frames' and " +
                 "the liner's shadows on the panel and the soft goods sharp to the millimetre.")]
        [SerializeField] float _shadowFirstCascade = 2.5f;
        [SerializeField] float _shadowSecondCascade = 30f;

        [Header("Instruments")]
        [Tooltip("The G needle's lag, s (a damped mechanical movement).")]
        [SerializeField] float _gNeedleSeconds = 0.15f;

        public IReadOnlyList<CockpitInteriorEntry> Interiors => _interiors;
        public float YawLimitDegrees => _yawLimitDegrees;
        public float PitchDownDegrees => _pitchDownDegrees;
        public float PitchUpDegrees => _pitchUpDegrees;
        public float DefaultFieldOfView => _defaultFieldOfView;
        public float MinFieldOfView => _minFieldOfView;
        public float MaxFieldOfView => _maxFieldOfView;
        public float FieldOfViewPerNotch => _fieldOfViewPerNotch;
        public float NearClip => _nearClip;
        public float ShakeMaxDegrees => _shakeMaxDegrees;
        public float ShakeFrequency => _shakeFrequency;
        public float ShakeFullG => _shakeFullG;
        public float ShakeFullDynamicPressure => _shakeFullDynamicPressure;
        public float GNeedleSeconds => _gNeedleSeconds;
        public float CabinReflectance => _cabinReflectance;
        public float WindowTransmittance => _windowTransmittance;
        public float SkyDomeFraction => _skyDomeFraction;
        public float SkyDomeTop => _skyDomeTop;
        public float ShadowFirstCascade => _shadowFirstCascade;
        public float ShadowSecondCascade => _shadowSecondCascade;

        public PanelLightLevel Level(PanelLightMode mode) => mode == PanelLightMode.Night ? _night : mode == PanelLightMode.Dim ? _dim : _day;

        /// <summary>The head-look limits as the pure model takes them.</summary>
        public HeadLookLimits HeadLimits => new HeadLookLimits(_yawLimitDegrees, _pitchDownDegrees, _pitchUpDegrees, _minFieldOfView, _maxFieldOfView,
            _defaultFieldOfView);

#if UNITY_EDITOR
        /// <summary>Content builder only: the interiors the art import found.</summary>
        public void EditorAuthorInteriors(List<CockpitInteriorEntry> interiors)
        {
            _interiors = interiors;
        }
#endif
    }
}
