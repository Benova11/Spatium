using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// One vehicle part: the home of its physical data (rules §9) and the address of its visual. The part
    /// frame's origin is the centre of its bounding cylinder, whose axis is +Z (the stack axis).
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Vehicles/Part", fileName = "Part")]
    public sealed class PartAsset : ScriptableObject
    {
        [SerializeField] string _id = "part";
        [SerializeField] string _displayName = "Part";
        [SerializeField] string _category = "structure";
        [Tooltip("What the part is and does, for the catalogue (factual, one or two sentences).")]
        [SerializeField, TextArea] string _description = "";

        [Header("Physical (SI)")]
        [SerializeField] double _dryMass;
        [SerializeField] double _radius;
        [SerializeField] double _length;
        [SerializeField] double _centreOfMassZ;
        [Tooltip("Lateral centre-of-mass offset from the part's axis, m, part frame (a capsule's trim offset, M5 brief §D).")]
        [SerializeField] double _centreOfMassX;
        [SerializeField] double _centreOfMassY;

        [Header("Structure")]
        [SerializeField] List<AttachNodeData> _attachNodes = new List<AttachNodeData>();
        [SerializeReference] List<PartModuleData> _modules = new List<PartModuleData>();
        [Tooltip("The compression the part's joints are sized to fail at, N (e.g. the content builder's sizing margin, 1.5 x its largest flight load: Core's ultimate factor 1.4 with ~7 % headroom); 0 = Core's fallback wall r/370. See StructuralLimitRules.")]
        [SerializeField] double _designCompression;

        [Header("Aerodynamics")]
        [SerializeField] PartAeroData _aero = new PartAeroData();

        [Header("Visual")]
        [Tooltip("Addressable address of the part's prefab (pivot at the centre of the bottom attach plane, long axis +Y).")]
        [SerializeField] string _visualAddress;
        [Tooltip("Where the bounding cylinder's centre sits above the art's pivot along the stack axis, metres.")]
        [SerializeField] double _visualCentreAbovePivot;

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the content builders; not available in a player.</summary>
        public void EditorAuthor(string id, string displayName, string category, double dryMass, double radius, double length,
            double centreOfMassZ, List<AttachNodeData> attachNodes, List<PartModuleData> modules, PartAeroData aero, string visualAddress)
        {
            _aero = aero;
            _id = id;
            _displayName = displayName;
            _category = category;
            _dryMass = dryMass;
            _radius = radius;
            _length = length;
            _centreOfMassZ = centreOfMassZ;
            _attachNodes = attachNodes;
            _modules = modules;
            _visualAddress = visualAddress;
        }

        /// <summary>Editor: the content builder sets the centre of mass, m, part frame (a capsule's offset toward its shield and lateral trim offset).</summary>
        public void EditorSetCentreOfMass(double x, double y, double z)
        {
            _centreOfMassX = x;
            _centreOfMassY = y;
            _centreOfMassZ = z;
        }

        /// <summary>Editor: the content builder sets the catalogue description.</summary>
        public void EditorSetDescription(string description) => _description = description;

        /// <summary>Editor: the content builder sets the modules a part's mechanism data defines (the landing leg from its sidecar).</summary>
        public void EditorSetModules(List<PartModuleData> modules) => _modules = modules ?? new List<PartModuleData>();

        /// <summary>Editor: the content builder sets the design compression the part's joints are sized to, N (0: the fallback rule).</summary>
        public void EditorSetDesignCompression(double designCompression) => _designCompression = designCompression;

        /// <summary>Editor: the art import sets the size and address measured from the mesh.</summary>
        public void EditorSetVisual(double radius, double length, double centreAbovePivot, string visualAddress, List<AttachNodeData> attachNodes)
        {
            _attachNodes = attachNodes;
            _radius = radius;
            _length = length;
            _visualCentreAbovePivot = centreAbovePivot;
            _visualAddress = visualAddress;
        }
#endif

        public string Id => _id;
        public string DisplayName => _displayName;
        public string Category => _category;

        /// <summary>The catalogue description (empty when none is authored).</summary>
        public string Description => _description;
        public double DryMass => _dryMass;
        public double Radius => _radius;
        public double Length => _length;
        public double CentreOfMassZ => _centreOfMassZ;

        /// <summary>Lateral centre-of-mass offset along the part's X, m.</summary>
        public double CentreOfMassX => _centreOfMassX;

        /// <summary>Lateral centre-of-mass offset along the part's Y, m.</summary>
        public double CentreOfMassY => _centreOfMassY;
        public IReadOnlyList<AttachNodeData> AttachNodes => _attachNodes;
        public IReadOnlyList<PartModuleData> Modules => _modules;

        /// <summary>The compression the part's joints are sized to fail at, N; 0 when the part takes Core's fallback wall.</summary>
        public double DesignCompression => _designCompression;

        /// <summary>Aerodynamic shape and coefficients (mapped to Core through <see cref="AeroShapeTable"/>).</summary>
        public PartAeroData Aero => _aero;
        public string VisualAddress => _visualAddress;
        public double VisualCentreAbovePivot => _visualCentreAbovePivot;
    }
}
