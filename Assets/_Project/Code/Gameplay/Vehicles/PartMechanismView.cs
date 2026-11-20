using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>
    /// On a part prefab with a mechanism (solar wings, an antenna, landing legs): the moving pieces' local poses stowed and
    /// deployed, written by the art import from the part's sidecar (<c>mechanism</c>: pivots, hinge axes, stowed and deployed
    /// angles, logical parents). A passive view: the prefab is saved stowed, and <see cref="SetDeployment"/> poses it — the
    /// modules that deploy these parts drive it when they exist. Every LOD's copy of a piece is a joint of its own.
    /// </summary>
    public sealed class PartMechanismView : MonoBehaviour
    {
        [SerializeField] Transform[] _joints = System.Array.Empty<Transform>();
        [SerializeField] Vector3[] _stowedPositions = System.Array.Empty<Vector3>();
        [SerializeField] Quaternion[] _stowedRotations = System.Array.Empty<Quaternion>();
        [SerializeField] Vector3[] _stowedScales = System.Array.Empty<Vector3>();
        [SerializeField] Vector3[] _deployedPositions = System.Array.Empty<Vector3>();
        [SerializeField] Quaternion[] _deployedRotations = System.Array.Empty<Quaternion>();
        [SerializeField] Vector3[] _deployedScales = System.Array.Empty<Vector3>();

        // The footpads (one per LOD) and the direction each slides as its strut compresses (toward the strut's hinge, in the
        // footpad's parent space): found once, on the first pose with a compression.
        int[] _strokeJoints;
        Vector3[] _strokeDirections;

        /// <summary>The import's author: the joints and their local poses in each state (parallel arrays).</summary>
        public void EditorAuthor(Transform[] joints, Vector3[] stowedPositions, Quaternion[] stowedRotations, Vector3[] stowedScales,
            Vector3[] deployedPositions, Quaternion[] deployedRotations, Vector3[] deployedScales)
        {
            _joints = joints;
            _stowedPositions = stowedPositions;
            _stowedRotations = stowedRotations;
            _stowedScales = stowedScales;
            _deployedPositions = deployedPositions;
            _deployedRotations = deployedRotations;
            _deployedScales = deployedScales;
        }

        /// <summary>
        /// Poses the mechanism: 0 stowed, 1 deployed. Values between interpolate each joint's local pose (exact at the ends; a
        /// stand-in for the hinge motion until the deploying modules animate it).
        /// </summary>
        public void SetDeployment(float fraction) => SetDeployment(fraction, 0f);

        /// <summary>
        /// Poses the mechanism (<see cref="SetDeployment(float)"/>) with a leg's strut compressed by <paramref name="compression"/>
        /// m: the footpad slides that far toward the strut's hinge along the line between them (the shock absorber's axis — the
        /// pad's pivot lies on it), so the pad stays on the ground the contact model puts it on while the body settles.
        /// </summary>
        public void SetDeployment(float fraction, float compression)
        {
            float t = Mathf.Clamp01(fraction);
            int count = Mathf.Min(_joints.Length, Mathf.Min(Mathf.Min(_stowedPositions.Length, _stowedRotations.Length), Mathf.Min(_stowedScales.Length,
                Mathf.Min(_deployedPositions.Length, Mathf.Min(_deployedRotations.Length, _deployedScales.Length)))));
            for (int i = 0; i < count; i++)
            {
                Transform joint = _joints[i];
                if (joint == null)
                {
                    continue;
                }

                joint.localPosition = Vector3.LerpUnclamped(_stowedPositions[i], _deployedPositions[i], t);
                joint.localRotation = Quaternion.SlerpUnclamped(_stowedRotations[i], _deployedRotations[i], t);
                joint.localScale = Vector3.LerpUnclamped(_stowedScales[i], _deployedScales[i], t);
            }

            if (compression > 0f && t >= 1f)
            {
                FindStrokeJoints(count);
                for (int k = 0; k < _strokeJoints.Length; k++)
                {
                    Transform pad = _joints[_strokeJoints[k]];
                    pad.localPosition += _strokeDirections[k] * (compression / Mathf.Max(1e-4f, pad.parent.lossyScale.x));
                }
            }
        }

        /// <summary>Each LOD's footpad and its matching strut (by the art's names: <c>footpad_LODn</c>, <c>main_strut_LODn</c>).</summary>
        void FindStrokeJoints(int count)
        {
            if (_strokeJoints != null)
            {
                return;
            }

            var pads = new System.Collections.Generic.List<int>();
            var directions = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                Transform pad = _joints[i];
                if (pad == null || !pad.name.StartsWith("footpad", System.StringComparison.Ordinal))
                {
                    continue;
                }

                string lod = pad.name.Substring("footpad".Length);
                for (int j = 0; j < count; j++)
                {
                    Transform strut = _joints[j];
                    if (strut == null || strut.name != "main_strut" + lod)
                    {
                        continue;
                    }

                    // The hinge in the pad's parent space: the strut's deployed origin, or the parent's origin when the pad hangs from the strut.
                    Vector3 hinge = pad.parent == strut ? Vector3.zero : _deployedPositions[j];
                    pads.Add(i);
                    directions.Add((hinge - _deployedPositions[i]).normalized);
                    break;
                }
            }

            _strokeJoints = pads.ToArray();
            _strokeDirections = directions.ToArray();
        }
    }
}
