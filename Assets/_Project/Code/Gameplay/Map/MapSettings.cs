using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>Tunables of the map view (flight-HUD UX §3, planning UX §3.3, §8): camera, zoom, line widths and the line styles.</summary>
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
        [SerializeField] Color _vehicleOrbitColour = new Color(0.357f, 0.761f, 0.812f);
        [SerializeField] Color _bodyOrbitColour = new Color(0.45f, 0.5f, 0.56f);
        [SerializeField] Color _vehicleColour = new Color(0.357f, 0.761f, 0.812f);
        [Tooltip("A body carries its surface marks (entry interface, splash, ground track) only while its disc is at least this wide on screen, px (UX gate B6).")]
        [SerializeField] float _minMarkedBodyPixels = 8f;

        [Header("Planning lines (planning UX §3.3)")]
        [Tooltip("text.primary: planned patches.")]
        [SerializeField] Color _plannedColour = new Color(0.902f, 0.918f, 0.933f);
        [Tooltip("line.strong: the target ghost and its SOI.")]
        [SerializeField] Color _ghostColour = new Color(0.353f, 0.404f, 0.459f);
        [Tooltip("line.subtle: the reference grid.")]
        [SerializeField] Color _gridColour = new Color(0.165f, 0.2f, 0.239f);
        [Tooltip("Brightness of patches 2 and 3 after the first (70 % / 45 %); later ones keep the last.")]
        [SerializeField] float[] _laterPatchBrightness = { 0.7f, 0.45f };
        [Tooltip("The current path after the first node: 1 px at 35 % (what happens if you do not burn).")]
        [SerializeField] float _unburntBrightness = 0.35f;
        [Tooltip("Thin lines (the unburnt path, the CA tie, the grid) as a fraction of the line width.")]
        [SerializeField] float _thinWidthFraction = 0.5f;
        [Tooltip("Dash patterns as (on, off) in screen pixels: current later patches 8/6, planned 4/4, dotted 2/3.")]
        [SerializeField] Vector2 _longDash = new Vector2(8f, 6f);
        [SerializeField] Vector2 _shortDash = new Vector2(4f, 4f);
        [SerializeField] Vector2 _dots = new Vector2(2f, 3f);
        [Header("Shadow and LOS rails (UX living-vehicle §3)")]
        [Tooltip("line.strong: the shadow rail, solid, inside the path (toward the body).")]
        [SerializeField] Color _shadowRailColour = new Color(0.353f, 0.404f, 0.459f);
        [Tooltip("text.secondary: the LOS rail, dotted, outside the path.")]
        [SerializeField] Color _lossRailColour = new Color(0.604f, 0.647f, 0.694f);
        [Tooltip("Rail widths, px: shadow 3, LOS 1.5.")]
        [SerializeField] float _shadowRailPixels = 3f;
        [SerializeField] float _lossRailPixels = 1.5f;
        [Tooltip("Each rail's distance from the path, px.")]
        [SerializeField] float _railOffsetPixels = 5f;
        [Tooltip("The LOS rail's dots as (on, off) px.")]
        [SerializeField] Vector2 _railDots = new Vector2(2f, 4f);
        [Tooltip("The rails are re-searched at most this often while the path changes (a node dragged), s of wall time.")]
        [SerializeField] float _railRefreshSeconds = 0.5f;
        [Tooltip("On a closed orbit the rails are searched over this many revolutions ahead, and searched again after this many (simulation time).")]
        [SerializeField] double _railRevolutions = 1.5;
        [SerializeField] double _railRefreshRevolutions = 0.5;
        [Tooltip("Home frames the drawn plan with this margin.")]
        [SerializeField] double _frameMargin = 1.15;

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
        public Color VehicleOrbitColour => _vehicleOrbitColour;
        public Color BodyOrbitColour => _bodyOrbitColour;
        public Color VehicleColour => _vehicleColour;
        public Color PlannedColour => _plannedColour;
        public Color GhostColour => _ghostColour;
        public Color GridColour => _gridColour;
        public float UnburntBrightness => _unburntBrightness;
        public float ThinWidthFraction => _thinWidthFraction;
        public Vector2 LongDash => _longDash;
        public float MinMarkedBodyPixels => _minMarkedBodyPixels;
        public Vector2 ShortDash => _shortDash;
        public Vector2 Dots => _dots;
        public double FrameMargin => _frameMargin;
        public Color ShadowRailColour => _shadowRailColour;
        public Color LossRailColour => _lossRailColour;
        public float ShadowRailPixels => _shadowRailPixels;
        public float LossRailPixels => _lossRailPixels;
        public float RailOffsetPixels => _railOffsetPixels;
        public Vector2 RailDots => _railDots;
        public float RailRefreshSeconds => _railRefreshSeconds;
        public double RailRevolutions => _railRevolutions;
        public double RailRefreshRevolutions => _railRefreshRevolutions;

        /// <summary>The brightness of the patch <paramref name="order"/> places after the first of its kind (0 → 100 %).</summary>
        public float LaterPatchBrightness(int order) =>
            order <= 0 || _laterPatchBrightness == null || _laterPatchBrightness.Length == 0 ? 1f
                : _laterPatchBrightness[System.Math.Min(order, _laterPatchBrightness.Length) - 1];
    }
}
