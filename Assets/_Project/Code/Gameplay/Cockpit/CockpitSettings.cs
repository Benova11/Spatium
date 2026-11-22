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
        [Tooltip("The displays' luminance, nits (physical part of their emission).")]
        public float displayNits;

        [Tooltip("A lit lamp's luminance, nits.")]
        public float lampNits;

        [Tooltip("Each panel floodlight, lumens (0 = off).")]
        public float floodLumens;
    }

    /// <summary>
    /// The cockpit's tunables, one home (rules §9; return UX §11): which parts have an interior, the head look's limits and field of
    /// view, the g-load vibration, the HUD overlay default, panel lighting and the displays' readability floor.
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
        [Tooltip("Reduce motion: no vibration.")]
        [SerializeField] bool _reduceMotion;

        [Header("HUD overlay (return UX §11.3)")]
        [SerializeField] CockpitOverlay _overlay = CockpitOverlay.Minimal;

        [Header("Panel lighting (return UX §11.4; F4 cycles DAY / DIM / NIGHT)")]
        [SerializeField] PanelLightLevel _day = new PanelLightLevel { displayNits = 220f, lampNits = 300f, floodLumens = 60f };
        [SerializeField] PanelLightLevel _dim = new PanelLightLevel { displayNits = 120f, lampNits = 160f, floodLumens = 20f };
        [Tooltip("Dark-adapted: displays at 25 %, floodlights off.")]
        [SerializeField] PanelLightLevel _night = new PanelLightLevel { displayNits = 55f, lampNits = 60f, floodLumens = 0f };

        // The one deliberate cheat (return UX §11.4): a display's emission is only partly physical. HDRP shows an emission E with
        // exposure weight w as E(1 - w) + E·w·exposure on screen, so the part E(1 - w) does not dim with exposure: a floor that keeps
        // the panel readable with the sunlit Earth in the window, while in a dark cabin the physical part dominates. The floor is
        // this post-exposure brightness; the view sets w = 1 - floor / E. Lamps use the same floor.
        [Tooltip("Displays' and lamps' brightness that does not follow exposure (post-exposure units; 0 = fully physical).")]
        [SerializeField] float _readabilityFloor = 0.6f;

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
        public bool ReduceMotion => _reduceMotion;
        public CockpitOverlay Overlay => _overlay;
        public float ReadabilityFloor => _readabilityFloor;
        public float GNeedleSeconds => _gNeedleSeconds;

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
