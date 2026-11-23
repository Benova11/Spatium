using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The site's vegetation (S6 T10): its plant meshes and materials, its vegetation map (site frame, sea level: R height, G shrubs, B
    /// grass, A sea oats) and the tiles of scattered plants round the camera, each a combined mesh under this piece (so they ride with the
    /// site through the floating origin). Passive: the presenter decides which tiles exist and what goes in them; the view keeps a small
    /// pool of tile objects and uploads what it is given.
    /// </summary>
    public sealed class SiteVegetationView : MonoBehaviour
    {
        [SerializeField] Texture2D _map;
        [SerializeField] float _mapExtent = 6000f;
        [SerializeField] Mesh[] _clumps = new Mesh[0];
        [SerializeField] Material[] _materials = new Material[0];

        readonly Stack<MeshFilter> _spare = new Stack<MeshFilter>();

        /// <summary>The vegetation map (readable) and the half extent it covers, m.</summary>
        public Texture2D Map => _map;

        public float MapExtent => _mapExtent;

        /// <summary>The plant kinds' meshes (shrub kinds and grass kinds in the order of the map's channels: palmetto, bush, grass, sea oats).</summary>
        public IReadOnlyList<Mesh> Clumps => _clumps;

        public MeshFilter AcquireTile()
        {
            if (_spare.Count > 0)
            {
                MeshFilter reused = _spare.Pop();
                reused.gameObject.SetActive(true);
                return reused;
            }

            var tile = new GameObject("Vegetation tile");
            tile.transform.SetParent(transform, false);
            var filter = tile.AddComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { name = "Vegetation tile", indexFormat = IndexFormat.UInt32 };
            filter.sharedMesh.MarkDynamic();
            var renderer = tile.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = _materials;
            // Small, many and close to the ground: they take the Sun's shadow, they cast none worth their cost.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return filter;
        }

        public void ReleaseTile(MeshFilter tile)
        {
            tile.gameObject.SetActive(false);
            _spare.Push(tile);
        }

        /// <summary>Uploads a tile: vertices and normals (site frame) and one index list per plant kind (the materials' order).</summary>
        public void SetTile(MeshFilter tile, List<Vector3> vertices, List<Vector3> normals, List<int>[] indices, Bounds bounds)
        {
            Mesh mesh = tile.sharedMesh;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = indices.Length;
            for (int k = 0; k < indices.Length; k++)
            {
                mesh.SetIndices(indices[k], MeshTopology.Triangles, k, false);
            }

            mesh.bounds = bounds;
        }

        void OnDestroy()
        {
            foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && filter.sharedMesh.name == "Vegetation tile")
                {
                    Destroy(filter.sharedMesh);
                }
            }
        }
    }
}
