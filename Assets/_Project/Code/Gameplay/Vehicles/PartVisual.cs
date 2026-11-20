using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>On a part prefab's root: what the art offers the part's view (its exhaust plumes). Data only.</summary>
    public sealed class PartVisual : MonoBehaviour
    {
        [SerializeField] EnginePlumeView[] _plumes = System.Array.Empty<EnginePlumeView>();

        public EnginePlumeView[] Plumes => _plumes;
    }
}
