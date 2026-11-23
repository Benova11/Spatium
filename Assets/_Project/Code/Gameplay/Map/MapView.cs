using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map's scene layer: its camera, body spheres, body orbits and the plan layer's patterned lines (trajectories,
    /// ghosts, grid). Passive — everything is set on it in map units (the presenter rescales the world so the focus is at the
    /// origin and the camera a fixed distance away, which is what lets one float scene show 50 m and 10¹³ m alike). Dashes are
    /// a tiled alpha-clipped texture, tiled in map units so they keep their screen length.
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        static readonly int ColourId = Shader.PropertyToID("_UnlitColor");
        static readonly int TextureId = Shader.PropertyToID("_UnlitColorMap");

        [SerializeField] Camera _camera;
        [SerializeField] Transform _root;
        [SerializeField] Mesh _sphere;
        [SerializeField] Material _bodyMaterial;
        [SerializeField] Material _lineMaterial;
        [SerializeField] Material _patternLineMaterial;
        [SerializeField] Texture2D _longDash;
        [SerializeField] Texture2D _shortDash;
        [SerializeField] Texture2D _dots;
        [SerializeField] int _layer;

        /// <summary>The dash textures by <see cref="MapLinePattern"/> (a table, built once from the serialized textures; none = solid).</summary>
        Texture2D[] _patterns;

        readonly List<MeshRenderer> _bodies = new List<MeshRenderer>();
        readonly List<LineRenderer> _lines = new List<LineRenderer>();
        readonly List<LineRenderer> _patternLines = new List<LineRenderer>();
        MaterialPropertyBlock _block;

        public Camera Camera => _camera;

        public void SetVisible(bool visible)
        {
            _camera.enabled = visible;
            _root.gameObject.SetActive(visible);
        }

        public void SetCameraPose(Vector3 position, Quaternion rotation)
        {
            _camera.transform.SetPositionAndRotation(position, rotation);
        }

        public void SetBodyCount(int count)
        {
            while (_bodies.Count < count)
            {
                var go = new GameObject("Body") { layer = _layer };
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = _sphere;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _bodyMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _bodies.Add(renderer);
            }

            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].gameObject.SetActive(i < count);
            }
        }

        public void SetBody(int index, Vector3 position, Quaternion rotation, float diameter, Color colour, Texture texture)
        {
            MeshRenderer renderer = _bodies[index];
            renderer.transform.SetLocalPositionAndRotation(position, rotation);
            // Whatever the sphere mesh's own size, the body is drawn at the diameter asked for.
            float scale = diameter / (2f * _sphere.bounds.extents.x);
            renderer.transform.localScale = new Vector3(scale, scale, scale);
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(ColourId, colour);
            if (texture != null)
            {
                _block.SetTexture(TextureId, texture);
            }

            renderer.SetPropertyBlock(_block);
        }

        /// <summary>Shows <paramref name="count"/> body-orbit lines (building more when needed).</summary>
        public void SetLineCount(int count) => SetPoolCount(_lines, count, "Body Orbit");

        /// <summary>Shows <paramref name="count"/> plan-layer lines (building more when needed).</summary>
        public void SetPatternLineCount(int count)
        {
            PatternLineCount = count;
            SetPoolCount(_patternLines, count, "Plan Line");
        }

        /// <summary>How many plan-layer lines are shown this frame (a later layer appends after them).</summary>
        public int PatternLineCount { get; private set; }

        void SetPoolCount(List<LineRenderer> pool, int count, string name)
        {
            while (pool.Count < count)
            {
                var go = new GameObject(name) { layer = _layer };
                go.transform.SetParent(_root, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _lineMaterial;
                line.useWorldSpace = false;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.numCornerVertices = 2;
                line.alignment = LineAlignment.View;
                pool.Add(line);
            }

            for (int i = 0; i < pool.Count; i++)
            {
                bool shown = i < count;
                if (pool[i].gameObject.activeSelf != shown)
                {
                    pool[i].gameObject.SetActive(shown);
                }
            }
        }

        /// <summary>
        /// Sets plan-layer line <paramref name="index"/>: <paramref name="pattern"/> repeats every <paramref name="period"/> map
        /// units along the line (ignored for <see cref="MapLinePattern.Solid"/>).
        /// </summary>
        public void SetPatternLine(int index, Vector3[] points, int count, Color colour, float width, bool closed, MapLinePattern pattern, float period)
        {
            LineRenderer line = _patternLines[index];
            line.positionCount = count;
            line.SetPositions(points);
            line.loop = closed;
            line.widthMultiplier = width;
            if (_patterns == null)
            {
                _patterns = new Texture2D[4];
                _patterns[(int)MapLinePattern.LongDash] = _longDash;
                _patterns[(int)MapLinePattern.ShortDash] = _shortDash;
                _patterns[(int)MapLinePattern.Dotted] = _dots;
            }

            Texture2D texture = (uint)pattern < (uint)_patterns.Length ? _patterns[(int)pattern] : null;

            bool patterned = texture != null && _patternLineMaterial != null;
            Material material = patterned ? _patternLineMaterial : _lineMaterial;
            if (line.sharedMaterial != material)
            {
                line.sharedMaterial = material;
            }

            line.textureMode = patterned ? LineTextureMode.Tile : LineTextureMode.Stretch;
            line.textureScale = new Vector2(patterned && period > 0f ? 1f / period : 1f, 1f);
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(ColourId, colour);
            if (patterned)
            {
                _block.SetTexture(TextureId, texture);
            }

            line.SetPropertyBlock(_block);
        }

        public void SetLine(int index, Vector3[] points, int count, Color colour, float width, bool closed)
        {
            LineRenderer line = _lines[index];
            line.positionCount = count;
            line.SetPositions(points);
            line.loop = closed;
            line.widthMultiplier = width;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(ColourId, colour);
            line.SetPropertyBlock(_block);
        }
    }
}
