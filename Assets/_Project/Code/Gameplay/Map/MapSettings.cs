using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>Tunables of the map view (UX spec §3).</summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Map", fileName = "MapSettings")]
    public sealed class MapSettings : ScriptableObject
    {
        [SerializeField] float _cameraDistanceUnits = 10f;
        [SerializeField] float _zoomPerNotch = 1.25f;
        [SerializeField] float _fastZoomPerNotch = 2f;
        [SerializeField] float _degreesPerPixel = 0.25f;
        [SerializeField] double _minViewDistance = 50.0;
        [SerializeField] double _maxViewDistance = 1e13;
        [SerializeField] float _zoomDampingSeconds = 0.12f;
        [SerializeField] float _lineWidthUnits = 0.022f;
        [SerializeField] float _minBodyDiameterUnits = 0.09f;
        [SerializeField] float _vehicleDiameterUnits = 0.07f;
        [SerializeField] int _samplesPerPatch = 256;
        [SerializeField] int _maxPatches = 5;
        [SerializeField] double _predictionHorizonSeconds = 40.0 * 86400.0;
        [SerializeField] float _predictionIntervalSeconds = 0.25f;
        [SerializeField] Color _vehicleOrbitColour = new Color(0.357f, 0.761f, 0.812f);
        [SerializeField] Color _bodyOrbitColour = new Color(0.45f, 0.5f, 0.56f);
        [SerializeField] Color _vehicleColour = new Color(0.357f, 0.761f, 0.812f);

        public float CameraDistanceUnits => _cameraDistanceUnits;
        public float ZoomPerNotch => _zoomPerNotch;
        public float FastZoomPerNotch => _fastZoomPerNotch;
        public float DegreesPerPixel => _degreesPerPixel;
        public double MinViewDistance => _minViewDistance;
        public double MaxViewDistance => _maxViewDistance;
        public float ZoomDampingSeconds => _zoomDampingSeconds;
        public float LineWidthUnits => _lineWidthUnits;
        public float MinBodyDiameterUnits => _minBodyDiameterUnits;
        public float VehicleDiameterUnits => _vehicleDiameterUnits;
        public int SamplesPerPatch => _samplesPerPatch;
        public int MaxPatches => _maxPatches;
        public double PredictionHorizonSeconds => _predictionHorizonSeconds;
        public float PredictionIntervalSeconds => _predictionIntervalSeconds;
        public Color VehicleOrbitColour => _vehicleOrbitColour;
        public Color BodyOrbitColour => _bodyOrbitColour;
        public Color VehicleColour => _vehicleColour;
    }
}
