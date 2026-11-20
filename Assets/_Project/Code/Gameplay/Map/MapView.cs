using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map's scene layer: its camera, body spheres and trajectory lines. Passive — everything is set on it
    /// in map units (the presenter rescales the world so the focus is at the origin and the camera a fixed
    /// distance away, which is what lets one float scene show 50 m and 10¹³ m alike).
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
        [SerializeField] int _layer;

        readonly List<MeshRenderer> _bodies = new List<MeshRenderer>();
        readonly List<LineRenderer> _lines = new List<LineRenderer>();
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

        public void SetLineCount(int count)
        {
            while (_lines.Count < count)
            {
                var go = new GameObject("Trajectory") { layer = _layer };
                go.transform.SetParent(_root, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _lineMaterial;
                line.useWorldSpace = false;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.numCornerVertices = 2;
                line.alignment = LineAlignment.View;
                _lines.Add(line);
            }

            for (int i = 0; i < _lines.Count; i++)
            {
                _lines[i].gameObject.SetActive(i < count);
            }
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
