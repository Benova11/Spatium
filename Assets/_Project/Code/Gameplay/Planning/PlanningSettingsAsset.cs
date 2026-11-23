using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using UnityEngine;

using System.Collections.Generic;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The one home of the planning tunables (rules §9): Core's <see cref="PredictionSettings"/> and <see cref="PlanningSettings"/>
    /// (mapped once at scope build, brief §H values by default) and the map's planning tools (planning UX §3, §8, §14): patches
    /// shown, the re-prediction cadence, the gizmo's rate drag and steps, the key repeat, the clutter rules.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Planning", fileName = "PlanningSettings")]
    public sealed class PlanningSettingsAsset : ScriptableObject
    {
        [Header("Prediction (Core, brief §H)")]
        [SerializeField] int _defaultPatchLimit = 4;
        [SerializeField] int _maxPatchLimit = 6;
        [SerializeField] double _maxHorizonSeconds = 30.0 * 86400.0;
        [SerializeField] double _fineTimeTolerance = 1e-6;
        [SerializeField] double _draggingTimeTolerance = 1e-3;
        [SerializeField] double _scanStepsPerOrbit = 180.0;
        [SerializeField] int _maxScanSamples = 200_000;
        [SerializeField] double _terrainSampleSpacing = 500.0;
        [SerializeField] int _maxTerrainSamples = 4096;
        [SerializeField] double _conicMatchTolerance = 1e-9;

        [Header("Planning (Core, UX §3.5–3.6)")]
        [SerializeField] double _imminentWindow = 60.0;
        [SerializeField] double _warpArrivalLead = 60.0;
        [SerializeField] double _stagingGap = 2.0;
        [SerializeField] double _minimumNodeSeparation = 1.0;

        [Header("Map read model (UX §3.3)")]
        [Tooltip("Patches drawn after the current one (UX §3.3: 3, setting 1–6).")]
        [SerializeField, Range(1, 6)] int _patchesShown = 3;
        [Tooltip("Real seconds between re-predictions while the vehicle is off rails (thrust, drag, physics).")]
        [SerializeField] float _repredictIntervalSeconds = 0.25f;

        [Header("Gizmo (UX §3.2)")]
        [Tooltip("Gizmo handles sit this far from the node on screen, px (review N15: 56 px covered a low orbit at Earth–Moon zoom).")]
        [SerializeField] float _handleDistancePixels = 40f;
        [SerializeField] float _handlePickPixels = 13f;
        [SerializeField] double _rateUnit = 1.0;
        [SerializeField] double _rateDisplacementPixels = 24.0;
        [SerializeField] double _rateCap = 500.0;
        [SerializeField] double _step = 1.0;
        [SerializeField] double _coarseFactor = 10.0;
        [SerializeField] double _fineFactor = 0.1;
        [SerializeField] double _timeStepSeconds = 10.0;
        [SerializeField] double _coarseTimeStepSeconds = 100.0;
        [SerializeField] double _fineTimeStepSeconds = 1.0;
        [SerializeField] float _repeatDelaySeconds = 0.4f;
        [SerializeField] float _repeatPerSecond = 10f;

        [Header("Map picking and clutter (UX §3.1, §8)")]
        [SerializeField] float _pathHoverPixels = 10f;
        [SerializeField] float _nodePickPixels = 10f;
        [SerializeField] float _bodyPickPixels = 12f;
        [SerializeField] int _maxLabels = 12;
        [SerializeField] float _mergePixels = 16f;
        [SerializeField] float _apsisLabelMinOrbitPixels = 40f;

        [Header("Burn line (UX §4.2)")]
        [Tooltip("Above this time to ignition the burn line is one quiet line.")]
        [SerializeField] double _burnCountdownSeconds = 600.0;

        [Header("Landing sites (UX §7.4)")]
        [Tooltip("Named landing sites offered on a body's object card; the first per body is its reference site.")]
        [SerializeField] NamedLandingSite[] _landingSites = { new NamedLandingSite() };

        [Header("Outbound planners (Core, M4 brief §C-§D; S5 T8)")]
        [Tooltip("The free return's prograde TLI first guess, m/s.")]
        [SerializeField] double _freeReturnGuess = Outbound.FreeReturnGuess;
        [Tooltip("The periselene the free return and the mid-course correction aim at, m above the datum.")]
        [SerializeField] double _periselene = Outbound.Periselene;
        [Tooltip("The free return's perigee on the way back, m above the parent's datum.")]
        [SerializeField] double _returnPerigee = Outbound.ReturnPerigee;
        [Tooltip("The descent orbit's periapsis above the datum, m.")]
        [SerializeField] double _descentPeriapsis = Outbound.DescentPeriapsis;
        [Tooltip("The deorbit this far (orbit angle) before the site, rad.")]
        [SerializeField] double _deorbitLead = Outbound.DeorbitLead;
        [Tooltip("The ascent as flown: orbit insertion this long after lift-off (s), this far downrange (rad), at this altitude (m).")]
        [SerializeField] double _insertionDelay = Outbound.InsertionDelay;
        [SerializeField] double _insertionArc = Outbound.InsertionArc;
        [SerializeField] double _parkingAltitude = Outbound.ParkingAltitude;
        [Tooltip("The first TLI no sooner than this after insertion, s; the lunar-orbit stay the launch plan accepts, s.")]
        [SerializeField] double _minimumCoast = Outbound.MinimumCoast;
        [SerializeField] double _minimumStay = Outbound.MinimumStay;
        [SerializeField] double _maximumStay = Outbound.MaximumStay;
        [Tooltip("The Sun over the site at touchdown: least, aimed at, greatest, rad.")]
        [SerializeField] double _sunLow = Outbound.SunLow;
        [SerializeField] double _sunAim = Outbound.SunAim;
        [SerializeField] double _sunHigh = Outbound.SunHigh;
        [Tooltip("The Sun's azimuth at touchdown at most this far off the approach's tail (the Sun behind the vehicle), rad.")]
        [SerializeField] double _sunBehindCone = Outbound.SunBehindCone;
        [Tooltip("The map offers the free-return TLI from an orbit whose apoapsis is inside this share of the target's distance.")]
        [SerializeField] double _parkingShare = Outbound.ParkingShare;

        static OutboundPlanningSettings Outbound => OutboundPlanningSettings.Default;

        /// <summary>Core's outbound planners' tunables from this asset.</summary>
        public OutboundPlanningSettings ToOutboundPlanningSettings() => new OutboundPlanningSettings(_freeReturnGuess, _periselene, _returnPerigee, _descentPeriapsis,
            _deorbitLead, _insertionDelay, _insertionArc, _parkingAltitude, _minimumCoast, _minimumStay, _maximumStay, _sunLow, _sunAim, _sunHigh,
            _sunBehindCone, _parkingShare);

        /// <summary>Core's prediction tunables from this asset.</summary>
        public PredictionSettings ToPredictionSettings() => new PredictionSettings(_defaultPatchLimit, _maxPatchLimit, _maxHorizonSeconds,
            _fineTimeTolerance, _draggingTimeTolerance, _scanStepsPerOrbit, _maxScanSamples, _terrainSampleSpacing, _maxTerrainSamples, _conicMatchTolerance);

        /// <summary>Core's planning tunables from this asset.</summary>
        public PlanningSettings ToPlanningSettings() =>
            new PlanningSettings(_imminentWindow, _warpArrivalLead, _stagingGap, _minimumNodeSeparation);

        /// <summary>The gizmo's rate drag and step rules from this asset.</summary>
        public GizmoRules ToGizmoRules() => new GizmoRules(_rateUnit, _rateDisplacementPixels, _rateCap, _step, _coarseFactor, _fineFactor);

        public int PatchesShown => _patchesShown;
        public float RepredictIntervalSeconds => _repredictIntervalSeconds;
        public float HandleDistancePixels => _handleDistancePixels;
        public float HandlePickPixels => _handlePickPixels;
        public double TimeStepSeconds => _timeStepSeconds;
        public double CoarseTimeStepSeconds => _coarseTimeStepSeconds;
        public double FineTimeStepSeconds => _fineTimeStepSeconds;
        public float RepeatDelaySeconds => _repeatDelaySeconds;
        public float RepeatPerSecond => _repeatPerSecond;
        public float PathHoverPixels => _pathHoverPixels;
        public float NodePickPixels => _nodePickPixels;
        public float BodyPickPixels => _bodyPickPixels;
        public int MaxLabels => _maxLabels;
        public float MergePixels => _mergePixels;
        public float ApsisLabelMinOrbitPixels => _apsisLabelMinOrbitPixels;
        public double BurnCountdownSeconds => _burnCountdownSeconds;

        /// <summary>The named landing sites (data).</summary>
        public System.Collections.Generic.IReadOnlyList<NamedLandingSite> LandingSites => _landingSites ?? System.Array.Empty<NamedLandingSite>();

        /// <summary>The first named site on <paramref name="body"/> (its id), if any.</summary>
        public bool TryGetSite(string body, out NamedLandingSite site)
        {
            IReadOnlyList<NamedLandingSite> sites = LandingSites;
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i] != null && sites[i].Body == body)
                {
                    site = sites[i];
                    return true;
                }
            }

            site = null;
            return false;
        }
    }
}
