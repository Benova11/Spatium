using UnityEngine;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>The panel's lamps (return UX §11.2), in the order the art lists them.</summary>
    public enum CockpitLamp
    {
        MasterAlarm = 0,
        MasterCaution = 1,
        Contact = 2,
        Drogue = 3,
        Main = 4,
        Stage = 5,
    }

    /// <summary>
    /// A cockpit interior on its prefab's root (passive, rules §6): the eye point, and setters for what moves or glows — lamps, the G
    /// meter's two needles, the chute-arm lever, the hand controller, the displays' and lamps' brightness, the floodlights and the
    /// entry plasma light. Every moving piece is posed on each of its LODs about an axis in its parent's space (authored by the content
    /// builder from the art's sidecar); angles come in degrees from the art's rest pose. No decisions here.
    /// </summary>
    public sealed class CockpitInteriorView : MonoBehaviour
    {
        static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");
        static readonly int EmissiveWeightId = Shader.PropertyToID("_EmissiveExposureWeight");

        [Header("Eye (prefab-root space)")]
        [SerializeField] Vector3 _eyePosition;
        [SerializeField] Quaternion _eyeRotation = Quaternion.identity;

        [Header("Lamps: every LOD's lens renderer and the lamp it belongs to")]
        [SerializeField] Renderer[] _lampRenderers = System.Array.Empty<Renderer>();
        [SerializeField] int[] _lampOf = System.Array.Empty<int>();

        [Header("G meter (dial scale from the art)")]
        [SerializeField] Hinge[] _gNeedle = System.Array.Empty<Hinge>();
        [SerializeField] Hinge[] _gMaxNeedle = System.Array.Empty<Hinge>();
        [SerializeField] float _dialMinG;
        [SerializeField] float _dialMaxG = 12f;
        [SerializeField] float _dialStartDegrees = -135f;
        [SerializeField] float _dialSweepDegrees = 270f;

        [Header("Switches and the hand controller")]
        [SerializeField] Hinge[] _chuteArm = System.Array.Empty<Hinge>();
        [SerializeField] float _chuteArmOnDegrees = 50f;
        [SerializeField] Hinge[] _controllerPitch = System.Array.Empty<Hinge>();
        [SerializeField] Vector3[] _controllerRollAxis = System.Array.Empty<Vector3>();
        [SerializeField] Vector3[] _controllerYawAxis = System.Array.Empty<Vector3>();
        [SerializeField] float _controllerMaxDegrees = 15f;

        [Header("Displays (left, centre, right, timer) and lights")]
        [SerializeField] Renderer[] _displays = System.Array.Empty<Renderer>();
        [SerializeField] Light[] _floods = System.Array.Empty<Light>();
        [SerializeField] Light _plasma;

        /// <summary>A moving piece on one LOD: its transform, rest rotation and hinge axis (in its parent's space).</summary>
        [System.Serializable]
        public struct Hinge
        {
            public Transform transform;
            public Quaternion rest;
            public Vector3 axis;
        }

        MaterialPropertyBlock _block;
        readonly bool[] _lit = new bool[6];
        float _lampNits = 1f, _lampWeight = 1f;

        /// <summary>The commander's eye in the interior root's space (position, and forward/up as a rotation).</summary>
        public Vector3 EyePosition => _eyePosition;

        public Quaternion EyeRotation => _eyeRotation;

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        /// <summary>Parents the interior to a part's art root at identity (the interior shares the part's frame).</summary>
        public void AttachTo(Transform partVisual)
        {
            if (transform.parent != partVisual)
            {
                transform.SetParent(partVisual, false);
                transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
        }

        public void SetLamp(CockpitLamp lamp, bool lit)
        {
            int index = (int)lamp;
            if (_lit[index] == lit)
            {
                return;
            }

            _lit[index] = lit;
            for (int i = 0; i < _lampRenderers.Length; i++)
            {
                if (_lampOf[i] == index)
                {
                    Glow(_lampRenderers[i], lit ? _lampNits : 0f, _lampWeight);
                }
            }
        }

        /// <summary>A lit lamp's luminance (nits) and its readability floor (post-exposure, see <see cref="CockpitSettings"/>).</summary>
        public void SetLampBrightness(float nits, float floor)
        {
            _lampNits = nits;
            _lampWeight = WeightFor(nits, floor);
            for (int i = 0; i < _lampRenderers.Length; i++)
            {
                Glow(_lampRenderers[i], _lit[_lampOf[i]] ? _lampNits : 0f, _lampWeight);
            }
        }

        /// <summary>The displays' luminance (nits) and readability floor.</summary>
        public void SetDisplayBrightness(float nits, float floor)
        {
            float weight = WeightFor(nits, floor);
            for (int i = 0; i < _displays.Length; i++)
            {
                Glow(_displays[i], nits, weight);
            }
        }

        /// <summary>The G meter: the needle at <paramref name="g"/> and the max-hold needle at <paramref name="maxG"/> (g, clamped to the dial).</summary>
        public void SetGMeter(float g, float maxG)
        {
            Pose(_gNeedle, DialAngle(g));
            Pose(_gMaxNeedle, DialAngle(maxG));
        }

        public void SetChuteArm(bool armed)
        {
            Pose(_chuteArm, armed ? _chuteArmOnDegrees : 0f);
        }

        /// <summary>The stick's deflection, each −1…1: pitch (forward +), roll (right +), yaw (twist right +).</summary>
        public void SetHandController(float pitch, float roll, float yaw)
        {
            for (int i = 0; i < _controllerPitch.Length; i++)
            {
                Hinge joint = _controllerPitch[i];
                joint.transform.localRotation = Quaternion.AngleAxis(pitch * _controllerMaxDegrees, joint.axis)
                                                * Quaternion.AngleAxis(roll * _controllerMaxDegrees, _controllerRollAxis[i])
                                                * Quaternion.AngleAxis(yaw * _controllerMaxDegrees, _controllerYawAxis[i]) * joint.rest;
            }
        }

        /// <summary>Each floodlight's output, lumens (0 turns them off).</summary>
        public void SetFloodlights(float lumens)
        {
            for (int i = 0; i < _floods.Length; i++)
            {
                _floods[i].enabled = lumens > 0f;
                _floods[i].intensity = lumens;
            }
        }

        /// <summary>The entry plasma's light through the windows (a later task drives it): colour and intensity, lumens; 0 = off.</summary>
        public void SetPlasmaLight(Color colour, float lumens)
        {
            if (_plasma == null)
            {
                return;
            }

            _plasma.enabled = lumens > 0f;
            _plasma.color = colour;
            _plasma.intensity = lumens;
        }

        float DialAngle(float g)
        {
            float t = Mathf.Clamp01((g - _dialMinG) / Mathf.Max(1e-3f, _dialMaxG - _dialMinG));
            return _dialStartDegrees + t * _dialSweepDegrees;
        }

        static void Pose(Hinge[] joints, float degrees)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i].transform.localRotation = Quaternion.AngleAxis(degrees, joints[i].axis) * joints[i].rest;
            }
        }

        static float WeightFor(float nits, float floor) => nits > 0f ? Mathf.Clamp01(1f - floor / nits) : 1f;

        void Glow(Renderer target, float nits, float weight)
        {
            _block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(_block);
            _block.SetColor(EmissiveColorId, new Color(nits, nits, nits, 1f));
            _block.SetFloat(EmissiveWeightId, weight);
            target.SetPropertyBlock(_block);
        }

#if UNITY_EDITOR
        /// <summary>Content builder only: the eye, lamps, dial scale and the displays.</summary>
        public void EditorAuthor(Vector3 eyePosition, Quaternion eyeRotation, Renderer[] lampRenderers, int[] lampOf, float[] dial, Renderer[] displays,
            Light[] floods, Light plasma)
        {
            _eyePosition = eyePosition;
            _eyeRotation = eyeRotation;
            _lampRenderers = lampRenderers;
            _lampOf = lampOf;
            _dialMinG = dial[0];
            _dialMaxG = dial[1];
            _dialStartDegrees = dial[2];
            _dialSweepDegrees = dial[3];
            _displays = displays;
            _floods = floods;
            _plasma = plasma;
        }

        /// <summary>Content builder only: the moving pieces (one entry per LOD each).</summary>
        public void EditorAuthorJoints(Hinge[] gNeedle, Hinge[] gMaxNeedle, Hinge[] chuteArm, float chuteArmOnDegrees, Hinge[] controllerPitch,
            Vector3[] controllerRollAxis, Vector3[] controllerYawAxis, float controllerMaxDegrees)
        {
            _gNeedle = gNeedle;
            _gMaxNeedle = gMaxNeedle;
            _chuteArm = chuteArm;
            _chuteArmOnDegrees = chuteArmOnDegrees;
            _controllerPitch = controllerPitch;
            _controllerRollAxis = controllerRollAxis;
            _controllerYawAxis = controllerYawAxis;
            _controllerMaxDegrees = controllerMaxDegrees;
        }
#endif
    }
}
