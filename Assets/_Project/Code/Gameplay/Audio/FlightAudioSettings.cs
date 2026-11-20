using Spatium.Services.Audio;
using UnityEngine;

namespace Spatium.Gameplay.Audio
{
    /// <summary>
    /// The flight soundscape's cues and tunables (rules §9): the one home of every number the mix uses (the open low-pass value
    /// is <see cref="AudioCue.OpenLowPassHz"/>; which engines are boosters is the part data's
    /// <c>EngineModuleData.IsSeaLevelEngine</c>). Levels are linear 0..1, frequencies in Hz, distances in m. Seeded by <c>AudioContentBuilder</c>; the cue references are written there too.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Flight audio", fileName = "FlightAudioSettings")]
    public sealed class FlightAudioSettings : ScriptableObject
    {
        [Header("Cues")]
        [SerializeField] AudioCue _boosterLoop;
        [SerializeField] AudioCue _vacuumLoop;
        [SerializeField] AudioCue _windLoop;
        [SerializeField] AudioCue _ignition;
        [SerializeField] AudioCue _stageSeparation;
        [SerializeField] AudioCue _alert;

        [Header("Engines")]
        [Tooltip("Level of the airborne component at full thrust, close up.")]
        [SerializeField, Range(0f, 1f)] float _engineAirGain = 1f;
        [Tooltip("Level of the structure-borne component at full thrust.")]
        [SerializeField, Range(0f, 1f)] float _engineStructureGain = 0.7f;
        [Tooltip("What fraction of the structure-borne level is heard in vacuum (a vehicle's own shell carries less than air does).")]
        [SerializeField, Range(0f, 1f)] float _structureTransmission = 0.5f;
        [Tooltip("Low-pass cut-off of the structure-borne sound in vacuum.")]
        [SerializeField] float _structureCutoffHz = 180f;
        [Tooltip("Pitch at idle throttle and at full throttle.")]
        [SerializeField] Vector2 _enginePitch = new Vector2(0.94f, 1.06f);

        [Header("Distance")]
        [Tooltip("The camera distance at which the airborne component is at full level; farther, it falls as 1/distance.")]
        [SerializeField] float _referenceDistance = 60f;
        [Tooltip("Floor of the distance attenuation.")]
        [SerializeField, Range(0f, 1f)] float _minDistanceFactor = 0.1f;

        [Header("Wind")]
        [SerializeField, Range(0f, 1f)] float _windGain = 0.8f;
        [Tooltip("The dynamic pressure at which the wind reaches full level, Pa (about an ascent's max-Q).")]
        [SerializeField] float _windFullDynamicPressure = 35000f;
        [Tooltip("Soft knee of the wind level, as a fraction of the full dynamic pressure: smaller rises faster from silence.")]
        [SerializeField, Range(0.01f, 2f)] float _windKnee = 0.25f;
        [Tooltip("Wind pitch at silence and at full level.")]
        [SerializeField] Vector2 _windPitch = new Vector2(0.85f, 1.15f);

        [Header("World bus")]
        [Tooltip("World bus level in the map view.")]
        [SerializeField, Range(0f, 1f)] float _mapWorldGain = 0.3f;
        [Tooltip("Seconds the world bus takes to fade between levels (map, warp, pause).")]
        [SerializeField] float _worldFadeSeconds = 0.6f;

        [Header("Events")]
        [SerializeField, Range(0f, 1f)] float _ignitionGain = 1f;
        [SerializeField, Range(0f, 1f)] float _separationGain = 1f;
        [SerializeField, Range(0f, 1f)] float _destroyedGain = 1f;
        [SerializeField] float _destroyedPitch = 0.5f;
        [SerializeField] float _destroyedLowPassHz = 900f;
        [SerializeField, Range(0f, 1f)] float _alertGain = 0.8f;

        public AudioCue BoosterLoop => _boosterLoop;
        public AudioCue VacuumLoop => _vacuumLoop;
        public AudioCue WindLoop => _windLoop;
        public AudioCue Ignition => _ignition;
        public AudioCue StageSeparation => _stageSeparation;
        public AudioCue Alert => _alert;

        public float EngineAirGain => _engineAirGain;
        public float EngineStructureGain => _engineStructureGain;
        public float StructureTransmission => _structureTransmission;
        public float StructureCutoffHz => _structureCutoffHz;
        public float EnginePitchIdle => _enginePitch.x;
        public float EnginePitchFull => _enginePitch.y;
        public float ReferenceDistance => _referenceDistance;
        public float MinDistanceFactor => _minDistanceFactor;
        public float WindGain => _windGain;
        public float WindFullDynamicPressure => _windFullDynamicPressure;
        public float WindKnee => _windKnee;
        public float WindPitchCalm => _windPitch.x;
        public float WindPitchFull => _windPitch.y;
        public float MapWorldGain => _mapWorldGain;
        public float WorldFadeSeconds => _worldFadeSeconds;
        public float IgnitionGain => _ignitionGain;
        public float SeparationGain => _separationGain;
        public float DestroyedGain => _destroyedGain;
        public float DestroyedPitch => _destroyedPitch;
        public float DestroyedLowPassHz => _destroyedLowPassHz;
        public float AlertGain => _alertGain;
    }
}
