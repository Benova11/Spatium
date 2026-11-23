using System.Collections.Generic;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The site's vegetation round the camera (S6 T10; after the camera): square tiles of the site frame within
    /// <see cref="LaunchLookSettings.VegetationRadius"/>, each a combined mesh of plants scattered over a 2.5 m grid — palmetto and scrub,
    /// grass, sea oats, by the vegetation map's densities (dense along the roads' verges, round the pad's perimeter and on the dunes) —
    /// thinning with distance in three steps (the far tiles fewer but larger plants), and rebuilt a few a frame as the camera moves. The
    /// scatter is a pure function of the cell (a hash), so a tile rebuilt is the same tile. Nothing above
    /// <see cref="LaunchLookSettings.VegetationCeiling"/>: from there the ground shader's own detail carries it.
    /// </summary>
    public sealed class SiteVegetationPresenter : IFramePresenter
    {
        const float Cell = 2.5f;

        sealed class Tile
        {
            public MeshFilter Filter;
            public int Lod;
            public bool Wanted;
        }

        readonly LaunchSiteView _site;
        readonly ICameraPose _camera;
        readonly LaunchLookSettings _settings;
        readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
        readonly List<long> _keys = new List<long>();
        readonly Stack<Tile> _spare = new Stack<Tile>();
        readonly List<Vector2Int> _offsets = new List<Vector2Int>();
        readonly List<Vector3> _vertices = new List<Vector3>(1 << 16);
        readonly List<Vector3> _normals = new List<Vector3>(1 << 16);
        readonly List<int>[] _indices = { new List<int>(1 << 15), new List<int>(1 << 15), new List<int>(1 << 15), new List<int>(1 << 15) };

        SiteVegetationView _view;
        Color[] _map;
        int _mapSize;
        Vector3[][] _clumpVertices;
        Vector3[][] _clumpNormals;
        int[][] _clumpTriangles;

        public SiteVegetationPresenter(LaunchSiteView site, ICameraPose camera, LaunchLookSettings settings)
        {
            _site = site;
            _camera = camera;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            SiteVegetationView view = _site.Vegetation;
            if (view == null || !view.isActiveAndEnabled)
            {
                return;
            }

            if (view != _view)
            {
                Bind(view);
            }

            Vector3 eye = view.transform.InverseTransformPoint(_camera.Position);
            float tileSize = _settings.VegetationTile;
            bool near = eye.y < _settings.VegetationCeiling && Mathf.Abs(eye.x) < view.MapExtent && Mathf.Abs(eye.z) < view.MapExtent;
            foreach (KeyValuePair<long, Tile> pair in _tiles)
            {
                pair.Value.Wanted = false;
            }

            int builds = 0;
            if (near)
            {
                int cx = Mathf.FloorToInt(eye.x / tileSize), cy = Mathf.FloorToInt(eye.z / tileSize);
                for (int i = 0; i < _offsets.Count; i++)
                {
                    int tx = cx + _offsets[i].x, ty = cy + _offsets[i].y;
                    Vector2 centre = new Vector2((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
                    float distance = Mathf.Max(0f, Vector2.Distance(centre, new Vector2(eye.x, eye.z)) - 0.7f * tileSize);
                    if (distance > _settings.VegetationRadius)
                    {
                        continue;
                    }

                    int lod = distance < _settings.VegetationNear ? 0 : distance < _settings.VegetationMid ? 1 : 2;
                    long key = ((long)tx << 32) ^ (uint)ty;
                    if (_tiles.TryGetValue(key, out Tile tile))
                    {
                        tile.Wanted = true;
                        if (tile.Lod == lod || builds >= _settings.VegetationBuildsPerFrame)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        if (builds >= _settings.VegetationBuildsPerFrame)
                        {
                            continue;
                        }

                        tile = _spare.Count > 0 ? _spare.Pop() : new Tile();
                        tile.Filter = view.AcquireTile();
                        _tiles.Add(key, tile);
                    }

                    tile.Wanted = true;
                    tile.Lod = lod;
                    Build(view, tile.Filter, tx, ty, lod);
                    builds++;
                }
            }

            _keys.Clear();
            foreach (KeyValuePair<long, Tile> pair in _tiles)
            {
                if (!pair.Value.Wanted)
                {
                    _keys.Add(pair.Key);
                }
            }

            for (int i = 0; i < _keys.Count; i++)
            {
                Tile tile = _tiles[_keys[i]];
                view.ReleaseTile(tile.Filter);
                tile.Filter = null;
                _spare.Push(tile);
                _tiles.Remove(_keys[i]);
            }
        }

        void Bind(SiteVegetationView view)
        {
            _view = view;
            _tiles.Clear();
            _map = view.Map.GetPixels();
            _mapSize = view.Map.width;
            int count = view.Clumps.Count;
            _clumpVertices = new Vector3[count][];
            _clumpNormals = new Vector3[count][];
            _clumpTriangles = new int[count][];
            for (int k = 0; k < count; k++)
            {
                _clumpVertices[k] = view.Clumps[k].vertices;
                _clumpNormals[k] = view.Clumps[k].normals;
                _clumpTriangles[k] = view.Clumps[k].triangles;
            }

            // Tiles nearest first (the builds a frame allows go to the nearest missing ones).
            _offsets.Clear();
            int reach = Mathf.CeilToInt(_settings.VegetationRadius / _settings.VegetationTile) + 1;
            for (int y = -reach; y <= reach; y++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    _offsets.Add(new Vector2Int(x, y));
                }
            }

            _offsets.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
        }

        void Build(SiteVegetationView view, MeshFilter filter, int tx, int ty, int lod)
        {
            _vertices.Clear();
            _normals.Clear();
            for (int k = 0; k < _indices.Length; k++)
            {
                _indices[k].Clear();
            }

            float tileSize = _settings.VegetationTile;
            float thin = lod == 0 ? 1f : lod == 1 ? _settings.VegetationMidShare : _settings.VegetationFarShare;
            float grow = lod == 0 ? 1f : lod == 1 ? _settings.VegetationGrowth.x : _settings.VegetationGrowth.y;
            int cells = Mathf.RoundToInt(tileSize / Cell);
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int j = 0; j < cells; j++)
            {
                for (int i = 0; i < cells; i++)
                {
                    int gx = tx * cells + i, gy = ty * cells + j;
                    uint h = Hash(gx, gy);
                    float r0 = Unit(h), r1 = Unit(h * 747796405u + 2891336453u), r2 = Unit(h ^ 0x9E3779B9u), r3 = Unit((h >> 7) * 2654435761u);
                    float x = (gx + 0.15f + 0.7f * r1) * Cell, z = (gy + 0.15f + 0.7f * r2) * Cell;
                    Color here = Sample(x, z, view.MapExtent);
                    // One plant a cell at most: which kind, by the map's densities thinned with distance.
                    float shrubs = here.g * thin, grass = (lod == 2 ? 0f : here.b * thin), oats = here.a * thin;
                    int kind;
                    if (r0 < shrubs)
                    {
                        kind = r3 < _settings.PalmettoShare ? 1 : 2;
                    }
                    else if (r0 < shrubs + grass)
                    {
                        kind = 0;
                    }
                    else if (r0 < shrubs + grass + oats)
                    {
                        kind = 3;
                    }
                    else
                    {
                        continue;
                    }

                    float scale = grow * (0.7f + 0.6f * r3);
                    float yaw = r1 * 6.2831853f;
                    var position = new Vector3(x, here.r - 0.05f, z);
                    Append(kind, position, Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), scale);
                    minY = Mathf.Min(minY, position.y);
                    maxY = Mathf.Max(maxY, position.y + 2f * scale);
                }
            }

            if (minY > maxY)
            {
                minY = maxY = 0f;
            }

            var bounds = new Bounds(new Vector3((tx + 0.5f) * tileSize, 0.5f * (minY + maxY), (ty + 0.5f) * tileSize),
                new Vector3(tileSize + 4f, maxY - minY + 2f, tileSize + 4f));
            view.SetTile(filter, _vertices, _normals, _indices, bounds);
        }

        void Append(int kind, Vector3 position, Quaternion rotation, float scale)
        {
            int start = _vertices.Count;
            Vector3[] vertices = _clumpVertices[kind];
            Vector3[] normals = _clumpNormals[kind];
            for (int v = 0; v < vertices.Length; v++)
            {
                _vertices.Add(position + rotation * (vertices[v] * scale));
                _normals.Add(rotation * normals[v]);
            }

            int[] triangles = _clumpTriangles[kind];
            List<int> indices = _indices[kind];
            for (int t = 0; t < triangles.Length; t++)
            {
                indices.Add(start + triangles[t]);
            }
        }

        Color Sample(float x, float z, float extent)
        {
            float u = (x + extent) / (2f * extent) * _mapSize - 0.5f, v = (z + extent) / (2f * extent) * _mapSize - 0.5f;
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, _mapSize - 2), j = Mathf.Clamp(Mathf.FloorToInt(v), 0, _mapSize - 2);
            float fu = Mathf.Clamp01(u - i), fv = Mathf.Clamp01(v - j);
            Color a = _map[j * _mapSize + i], b = _map[j * _mapSize + i + 1], c = _map[(j + 1) * _mapSize + i], d = _map[(j + 1) * _mapSize + i + 1];
            return Color.LerpUnclamped(Color.LerpUnclamped(a, b, fu), Color.LerpUnclamped(c, d, fu), fv);
        }

        static uint Hash(int x, int y)
        {
            uint h = (uint)x * 1597334677u ^ (uint)y * 3812015801u;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }

        static float Unit(uint h) => (h & 0xffffffu) * (1f / 16777216f);
    }
}
