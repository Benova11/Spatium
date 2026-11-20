using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// How the design shows in the hall (UX spec §4, §7): highlight tints, the ghost's materials, the attach-node markers and
    /// the pick collider's mesh. Tints are HDR emissive colours in nits (HDRP's physical units), so they read the same under
    /// the hall's fixed exposure. Data only (rules §9).
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Assembly Presentation", fileName = "AssemblyPresentationSettings")]
    public sealed class AssemblyPresentationSettings : ScriptableObject
    {
        [Header("Highlight (emissive tint, nits)")]
        [SerializeField, ColorUsage(false, true)] Color _hoverTint = new Color(0.9f, 0.92f, 0.95f) * 18f;
        [SerializeField, ColorUsage(false, true)] Color _selectedTint = new Color(0.357f, 0.761f, 0.812f) * 60f;
        [SerializeField, ColorUsage(false, true)] Color _siblingTint = new Color(0.357f, 0.761f, 0.812f) * 24f;
        [SerializeField, ColorUsage(false, true)] Color _looseTint = new Color(0.89f, 0.651f, 0.231f) * 30f;

        [Header("Ghost")]
        [SerializeField] Material _ghostMaterial;
        [SerializeField] Material _ghostIncompatibleMaterial;

        [Header("Attach-node markers")]
        [SerializeField] Mesh _nodeMarkerMesh;
        [SerializeField] Material _nodeMarkerMaterial;
        [SerializeField] Color _nodeFreeColour = new Color(0.353f, 0.404f, 0.459f);
        [SerializeField] Color _nodeCompatibleColour = new Color(0.357f, 0.761f, 0.812f);
        [SerializeField] Color _nodeIncompatibleColour = new Color(0.89f, 0.651f, 0.231f);
        [SerializeField] Color _nodeSnappedColour = new Color(0.75f, 0.95f, 1f);

        [Tooltip("Smallest marker diameter, m, so the nodes of small parts stay visible.")]
        [SerializeField] float _nodeMarkerMinDiameter = 0.6f;

        [Header("Picking")]
        [Tooltip("The mesh of a part's pick collider: a unit cylinder (Unity's: 2 tall, 1 wide), scaled to the part's bounding cylinder.")]
        [SerializeField] Mesh _pickCylinderMesh;

        public Color HoverTint => _hoverTint;
        public Color SelectedTint => _selectedTint;
        public Color SiblingTint => _siblingTint;
        public Color LooseTint => _looseTint;
        public Material GhostMaterial => _ghostMaterial;
        public Material GhostIncompatibleMaterial => _ghostIncompatibleMaterial;
        public Mesh NodeMarkerMesh => _nodeMarkerMesh;
        public Material NodeMarkerMaterial => _nodeMarkerMaterial;
        public Color NodeFreeColour => _nodeFreeColour;
        public Color NodeCompatibleColour => _nodeCompatibleColour;
        public Color NodeIncompatibleColour => _nodeIncompatibleColour;
        public Color NodeSnappedColour => _nodeSnappedColour;
        public float NodeMarkerMinDiameter => _nodeMarkerMinDiameter;
        public Mesh PickCylinderMesh => _pickCylinderMesh;
    }
}
