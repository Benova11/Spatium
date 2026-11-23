using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The launch site's ground patch (Sprint 6 T2: Spatium/Terrain/Ground, its rings authored in the site frame). Passive: the pad set
    /// it surrounds is set on it — the apron's half size, the flame trench's half width and depth, and the apron's height above sea
    /// level (GroundShape.hlsl sinks the ground under the apron and carries the trench's run-out back up to the natural ground).
    /// </summary>
    public sealed class SiteGroundView : MonoBehaviour
    {
        static readonly int ApronId = Shader.PropertyToID("_GroundApron");

        [SerializeField] Renderer[] _rings = new Renderer[0];

        MaterialPropertyBlock _block;

        public void SetApron(float halfSize, float trenchHalfWidth, float trenchDepth, float apronAltitude)
        {
            _block ??= new MaterialPropertyBlock();
            _block.SetVector(ApronId, new Vector4(halfSize, trenchHalfWidth, trenchDepth, apronAltitude));
            for (int i = 0; i < _rings.Length; i++)
            {
                _rings[i].SetPropertyBlock(_block);
            }
        }
    }
}
