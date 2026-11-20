using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The integration hall's dimensions (vehicle-assembly UX spec §2.2, §15.2). One home: the scene builder builds the hall
    /// from these, the camera and the cut-away read them, the UI's height ruler reads <see cref="ClearHeight"/>.
    /// Scene metres; the hall floor's centre is the scene origin and the vehicle axis is the scene's +Y through it.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Assembly Hall", fileName = "AssemblyHallSettings")]
    public sealed class AssemblyHallSettings : ScriptableObject
    {
        [Tooltip("Half the hall's inner width along X and Z, m (the hall is square).")]
        [SerializeField] float _halfWidth = 35f;

        [Tooltip("Clear height under the roof structure, m. Taller vehicles are allowed: the roof bay opens.")]
        [SerializeField] float _clearHeight = 120f;

        [Tooltip("Height of the integration stand's top plane above the floor, m: the vehicle's lowest point rests here (the datum).")]
        [SerializeField] float _standPlaneHeight = 2.5f;

        [Tooltip("Radius of the integration stand's top plate, m.")]
        [SerializeField] float _standRadius = 7.5f;

        [Tooltip("Distance from the vehicle axis at which loose parts are laid on the floor, m.")]
        [SerializeField] float _looseRowDistance = 18f;

        [Tooltip("Gap between loose parts laid side by side on the floor, m.")]
        [SerializeField] float _looseSpacing = 2f;

        /// <summary>Half the hall's inner width, m.</summary>
        public float HalfWidth => _halfWidth;

        /// <summary>Clear height under the roof, m.</summary>
        public float ClearHeight => _clearHeight;

        /// <summary>The stand's top plane (the datum) above the floor, m.</summary>
        public float StandPlaneHeight => _standPlaneHeight;

        /// <summary>The stand's top plate radius, m.</summary>
        public float StandRadius => _standRadius;

        /// <summary>Where the loose-part row starts, m from the axis.</summary>
        public float LooseRowDistance => _looseRowDistance;

        /// <summary>Gap between loose parts, m.</summary>
        public float LooseSpacing => _looseSpacing;
    }
}
