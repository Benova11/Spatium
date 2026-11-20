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
        public void SetDeployment(float fraction)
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
        }
    }
}
