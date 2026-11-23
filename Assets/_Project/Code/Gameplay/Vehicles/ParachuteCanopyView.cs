using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>How a parachute set looks (UX return-and-entry §10.1 states, drawn in the world).</summary>
    public enum CanopyLook
    {
        Hidden,

        /// <summary>Out and filling or held reefed: narrow, long.</summary>
        Reefed,

        /// <summary>Disreefed: the canopies open.</summary>
        Open,

        /// <summary>Torn: shreds streaming on the risers.</summary>
        Torn,
    }

    /// <summary>
    /// One parachute set in the world (functional, not final look: a later look task replaces the meshes and materials): up to
    /// <see cref="MaxCanopies"/> canopies, each a dome on its risers from the attach point, clustered about the riser line. A passive view
    /// built by the art import (<c>FX/Parachute</c>: the dome child and the riser line); <see cref="SetPose"/> places it each frame.
    /// </summary>
    public sealed class ParachuteCanopyView : MonoBehaviour
    {
        public const int MaxCanopies = 3;

        [SerializeField] Transform[] _canopies = new Transform[0];
        [SerializeField] LineRenderer[] _risers = new LineRenderer[0];
        [SerializeField] Material _torn;
        [SerializeField] Material _open;

        readonly Vector3[] _line = new Vector3[2];
        CanopyLook _look = (CanopyLook)(-1);
        int _count = -1;

        /// <summary>
        /// Places the set: risers from <paramref name="attach"/> (scene) along <paramref name="trail"/> (unit, scene: down the airflow) to
        /// canopies of <paramref name="count"/>, each <paramref name="diameter"/> m across, <paramref name="distance"/> m out.
        /// </summary>
        public void SetPose(Vector3 attach, Vector3 trail, int count, float diameter, float distance, CanopyLook look)
        {
            count = Mathf.Clamp(count, 0, Mathf.Min(MaxCanopies, _canopies.Length));
            if (look != _look || count != _count)
            {
                _look = look;
                _count = count;
                for (int i = 0; i < _canopies.Length; i++)
                {
                    bool shown = look != CanopyLook.Hidden && i < count;
                    _canopies[i].gameObject.SetActive(shown);
                    _risers[i].gameObject.SetActive(shown);
                    if (shown && _canopies[i].TryGetComponent(out MeshRenderer renderer))
                    {
                        renderer.sharedMaterial = look == CanopyLook.Torn ? _torn : _open;
                    }
                }
            }

            if (look == CanopyLook.Hidden)
            {
                return;
            }

            Quaternion along = Quaternion.LookRotation(trail, Mathf.Abs(trail.y) < 0.9f ? Vector3.up : Vector3.right);
            float spread = count > 1 ? 0.55f * diameter : 0f;
            float depth = look == CanopyLook.Reefed ? diameter * 1.6f : diameter * 0.55f;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / Mathf.Max(1, count);
                Vector3 offset = along * new Vector3(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread, 0f);
                Vector3 centre = attach + trail * distance + offset;
                Transform canopy = _canopies[i];
                canopy.SetPositionAndRotation(centre, Quaternion.LookRotation(-(centre - attach).normalized, along * Vector3.up));
                canopy.localScale = new Vector3(diameter, diameter, depth);
                _line[0] = attach;
                _line[1] = centre;
                _risers[i].positionCount = 2;
                _risers[i].SetPositions(_line);
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor authoring entry point for the art import; not available in a player.</summary>
        public void EditorAuthor(Transform[] canopies, LineRenderer[] risers, Material open, Material torn)
        {
            _canopies = canopies;
            _risers = risers;
            _open = open;
            _torn = torn;
        }
#endif
    }
}
