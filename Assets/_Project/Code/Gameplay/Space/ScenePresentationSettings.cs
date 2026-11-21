using UnityEngine;

namespace Spatium.Gameplay.Space
{
    /// <summary>
    /// Tunables of the local scene window (rules §9, ADR-0012): where the floating origin anchors, how far local space
    /// reaches, how the focus is framed, and how far the engine plumes open as the air thins. SI units.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Scene Presentation", fileName = "ScenePresentationSettings")]
    public sealed class ScenePresentationSettings : ScriptableObject
    {
        [Header("Floating origin")]
        [Tooltip("Below this altitude the origin is anchored to a point fixed to the body's surface, m.")]
        [SerializeField] double _surfaceAnchorCeiling = 80000.0;
        [Tooltip("How far the focus may travel from the surface anchor before the origin re-anchors to it, m.")]
        [SerializeField] double _reanchorDistance = 3000.0;

        [Header("Local space")]
        [Tooltip("Beyond this distance from the origin a vehicle is not drawn in local space, m.")]
        [SerializeField] double _vehicleRange = 300000.0;
        [Tooltip("Beyond this distance from the origin the launch facility is not drawn, m.")]
        [SerializeField] double _launchSiteRange = 250000.0;

        [Header("Framing")]
        [Tooltip("Framing distance per metre of the focused vehicle's extent (farthest part from its centre of mass).")]
        [SerializeField] double _framingExtentFactor = 2.6;
        [Tooltip("Framing distance added to the extent term, m.")]
        [SerializeField] double _framingMargin = 12.0;

        [Header("Effects")]
        [Tooltip("Decades of ambient pressure below sea level over which an exhaust plume opens from its sea-level shape to its "
                 + "vacuum shape (3: fully open at a thousandth of sea-level pressure, about 48 km on Earth).")]
        [SerializeField] double _plumeOpenPressureDecades = 3.0;
        [Tooltip("Below this height above loose airless ground a firing engine blows dust off it (none above, full on the ground), m.")]
        [SerializeField] double _dustOnsetHeight = 30.0;
        [Tooltip("Blown dust dims with the Sun's last elevation above the horizon: fully sunlit from this sine of elevation up.")]
        [SerializeField] double _dustSunlitElevationSine = 0.1;
        [Tooltip("Blown dust looked at toward the Sun is this many times brighter on top of its sunlit brightness (forward scattering).")]
        [SerializeField] double _dustForwardScatter = 3.0;
        [Tooltip("How tightly the forward-scattered glow gathers round the Sun's direction (a power of the cosine).")]
        [SerializeField] double _dustForwardScatterPower = 4.0;

        public double SurfaceAnchorCeiling => _surfaceAnchorCeiling;
        public double ReanchorDistance => _reanchorDistance;
        public double VehicleRange => _vehicleRange;
        public double LaunchSiteRange => _launchSiteRange;
        public double FramingExtentFactor => _framingExtentFactor;
        public double FramingMargin => _framingMargin;
        public double PlumeOpenPressureDecades => _plumeOpenPressureDecades;
        public double DustOnsetHeight => _dustOnsetHeight;
        public double DustSunlitElevationSine => _dustSunlitElevationSine;
        public double DustForwardScatter => _dustForwardScatter;
        public double DustForwardScatterPower => _dustForwardScatterPower;
    }
}
