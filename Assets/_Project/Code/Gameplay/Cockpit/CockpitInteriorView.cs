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
        [SerializeField] Light[] _cabinFloods = System.Array.Empty<Light>();
        [SerializeField] Light _plasma;

        [Header("Daylight through the windows (one fill light inside each window: the bounce of what comes in)")]
        [SerializeField] Light[] _windowFills = System.Array.Empty<Light>();
        [Tooltip("Each window's normal into the cabin and its glass area, in the interior root's space (m²).")]
        [SerializeField] Vector3[] _windowInward = System.Array.Empty<Vector3>();
        [SerializeField] float[] _windowArea = System.Array.Empty<float>();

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
        float _lampBrightness = 1f;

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
                    Glow(_lampRenderers[i], lit ? _lampBrightness : 0f);
                }
            }
        }

        /// <summary>A lit lamp's brightness, post-exposure (see <see cref="CockpitSettings"/>: the one cheat).</summary>
        public void SetLampBrightness(float brightness)
        {
            _lampBrightness = brightness;
            for (int i = 0; i < _lampRenderers.Length; i++)
            {
                Glow(_lampRenderers[i], _lit[_lampOf[i]] ? _lampBrightness : 0f);
            }
        }

        /// <summary>The displays' brightness, post-exposure (see <see cref="CockpitSettings"/>: the one cheat).</summary>
        public void SetDisplayBrightness(float brightness)
        {
            for (int i = 0; i < _displays.Length; i++)
            {
                Glow(_displays[i], brightness);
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

        /// <summary>Each panel floodlight's and each cabin floodlight's output, lumens (0 turns them off).</summary>
        public void SetFloodlights(float panelLumens, float cabinLumens)
        {
            Flood(_floods, panelLumens);
            Flood(_cabinFloods, cabinLumens);
        }

        static void Flood(Light[] lights, float lumens)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].enabled = lumens > 0f;
                lights[i].intensity = lumens;
            }
        }

        /// <summary>How many windows the interior has (each with a fill light).</summary>
        public int WindowCount => _windowFills.Length;

        /// <summary>A window's normal into the cabin, world space (unit).</summary>
        public Vector3 WindowInward(int window) => transform.TransformDirection(_windowInward[window]).normalized;

        /// <summary>A window's glass area, m².</summary>
        public float WindowArea(int window) => _windowArea[window];

        /// <summary>The daylight a window lets in, bounced into the cabin: its fill light's colour and flux, lumens (0 = off).</summary>
        public void SetWindowFill(int window, Color colour, float lumens)
        {
            Light fill = _windowFills[window];
            bool on = lumens > 1f;
            if (fill.enabled != on)
            {
                fill.enabled = on;
            }

            if (on)
            {
                fill.color = colour;
                fill.intensity = lumens;
            }
        }

        /// <summary>The entry plasma's light through the windows: colour and intensity, lumens; 0 = off.</summary>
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

        /// <summary>
        /// Emission at a post-exposure brightness: exposure weight 0, so HDRP shows the colour as it is whatever the scene exposure.
        /// (A weight near 1 with a physical luminance overflows HDRP's half-precision emission under a daylight exposure.)
        /// </summary>
        void Glow(Renderer target, float brightness)
        {
            _block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(_block);
            // A vector: SetColor would treat it as sRGB and raise it to the 2.2 power.
            _block.SetVector(EmissiveColorId, new Vector4(brightness, brightness, brightness, 1f));
            _block.SetFloat(EmissiveWeightId, 0f);
            target.SetPropertyBlock(_block);
        }

#if UNITY_EDITOR
        /// <summary>Content builder only: the eye, lamps, dial scale and the displays.</summary>
        public void EditorAuthor(Vector3 eyePosition, Quaternion eyeRotation, Renderer[] lampRenderers, int[] lampOf, float[] dial, Renderer[] displays,
            Light[] floods, Light[] cabinFloods, Light plasma)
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
            _cabinFloods = cabinFloods;
            _plasma = plasma;
        }

        /// <summary>Content builder only: the windows' fill lights, normals into the cabin and areas.</summary>
        public void EditorAuthorWindows(Light[] fills, Vector3[] inward, float[] areas)
        {
            _windowFills = fills;
            _windowInward = inward;
            _windowArea = areas;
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
