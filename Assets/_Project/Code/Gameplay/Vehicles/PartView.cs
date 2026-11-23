using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// One part's visual. Passive (rules §6): pose and engine output are set on it. The visual child is offset
    /// so that this transform sits at the part frame's origin (the centre of the bounding cylinder) while the
    /// art's pivot is the bottom attach plane.
    /// </summary>
    public sealed class PartView : MonoBehaviour
    {
        static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");

        EnginePlumeView[] _plumes = System.Array.Empty<EnginePlumeView>();
        Renderer[] _exterior = System.Array.Empty<Renderer>();
        PartMechanismView _mechanism;
        bool _exteriorVisible = true;
        MaterialPropertyBlock _block;
        Color _glow = Color.black;

        public string PartId { get; private set; }

        public int InstanceId { get; private set; }

        public void Bind(string partId, int instanceId)
        {
            PartId = partId;
            InstanceId = instanceId;
        }

        public void SetPlumes(EnginePlumeView[] plumes)
        {
            _plumes = plumes;
        }

        /// <summary>
        /// The part's art: the visual's root (where the part's art frame is, so an interior made in the same frame parents to it at
        /// identity) and its shell renderers (the exterior a cockpit view hides). Set once when the view is built.
        /// </summary>
        public void SetVisual(Transform visual, Renderer[] exterior)
        {
            Visual = visual;
            _exterior = exterior;
            _exteriorVisible = true;
        }

        /// <summary>The part's art root; null for a placeholder.</summary>
        public Transform Visual { get; private set; }

        /// <summary>Shows or hides the part's exterior shell (hidden while the camera is inside it).</summary>
        public void SetExteriorVisible(bool visible)
        {
            if (visible == _exteriorVisible)
            {
                return;
            }

            _exteriorVisible = visible;
            for (int i = 0; i < _exterior.Length; i++)
            {
                _exterior[i].enabled = visible;
            }
        }

        /// <summary>
        /// The part's own incandescence (entry heating): its shell's emission, linear nits (black = none). A part whose art has an
        /// emission mask (the heat shield's stagnation region) glows where the mask says; any other glows all over.
        /// </summary>
        public void SetGlow(Color radiance)
        {
            if (radiance == _glow)
            {
                return;
            }

            _glow = radiance;
            _block ??= new MaterialPropertyBlock();
            bool dark = radiance.r <= 0f && radiance.g <= 0f && radiance.b <= 0f;
            for (int i = 0; i < _exterior.Length; i++)
            {
                if (dark)
                {
                    // Cold again: no property block, so the shell is back in the SRP batcher.
                    _exterior[i].SetPropertyBlock(null);
                    continue;
                }

                _block.Clear();
                // A vector, not a colour: SetColor would treat the value as sRGB and raise it to the 2.2 power (S5 T7: a 10⁶-nit shield
                // became 10¹³ and whited out every close entry shot). The radiance is linear nits already.
                _block.SetVector(EmissiveColorId, new Vector4(radiance.r, radiance.g, radiance.b, 1f));
                _exterior[i].SetPropertyBlock(_block);
            }
        }

        /// <summary>The part's moving pieces (legs), if its art has any; set once when the view is built.</summary>
        public void SetMechanism(PartMechanismView mechanism)
        {
            _mechanism = mechanism;
        }

        /// <summary>
        /// Poses the part's mechanism: 0 stowed, 1 deployed, and how far a leg's strut is compressed, m (no-op for a part without one).
        /// </summary>
        public void SetDeployment(float fraction, float compression)
        {
            if (_mechanism != null)
            {
                _mechanism.SetDeployment(fraction, compression);
            }
        }

        public void SetLocalPose(Vector3 position, Quaternion rotation)
        {
            transform.SetLocalPositionAndRotation(position, rotation);
        }

        /// <summary>The engine's plumes: thrust level 0..1 and how far they have opened with the thinning air, 0..1.</summary>
        public void SetEngineOutput(float level, float expansion)
        {
            for (int i = 0; i < _plumes.Length; i++)
            {
                _plumes[i].SetOutput(level, expansion);
            }
        }
    }
}
