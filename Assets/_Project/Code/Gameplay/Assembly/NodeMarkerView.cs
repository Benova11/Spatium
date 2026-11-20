using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// One attach-node marker (UX §7): a flat ring at the node, its axis along the node direction, at the node's diameter,
    /// coloured by its state. Passive: pose, size and colour are set on it.
    /// </summary>
    public sealed class NodeMarkerView : MonoBehaviour
    {
        static readonly int UnlitColorId = Shader.PropertyToID("_UnlitColor");

        Renderer _renderer;
        MaterialPropertyBlock _block;
        Color _colour = Color.clear;

        /// <summary>Called once by the factory.</summary>
        public void Setup(Renderer renderer)
        {
            _renderer = renderer;
            _block = new MaterialPropertyBlock();
        }

        /// <summary>Places the ring at <paramref name="position"/> facing <paramref name="direction"/>, <paramref name="diameter"/> metres across.</summary>
        public void SetPose(Vector3 position, Vector3 direction, float diameter)
        {
            transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, direction));
            transform.localScale = new Vector3(diameter, diameter, diameter);
        }

        public void SetColour(Color colour)
        {
            if (colour == _colour)
            {
                return;
            }

            _colour = colour;
            _block.SetColor(UnlitColorId, colour);
            _renderer.SetPropertyBlock(_block);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }
    }
}
