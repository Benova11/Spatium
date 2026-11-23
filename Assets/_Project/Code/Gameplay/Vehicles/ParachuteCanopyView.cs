using Spatium.Gameplay.Recovery;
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
    /// One parachute set in the world (passive, rules §6; T5's seam, T7's look): up to <see cref="MaxCanopies"/> canopies of the canopy
    /// look (<see cref="CanopyView"/>: ringsail meshes with their lines and risers, shaped by the canopy shader — inflation, reefing,
    /// breathing, tears), clustered about the riser line, each canopy breathing at its own phase. The drogue's conical-ribbon look is used
    /// for sets below the drogue size, the main's ringsail above it. Built by EntryLookContentBuilder (<c>FX/Parachute</c>);
    /// <see cref="SetPose"/> places it each frame (ParachutesPresenter, from Core's read-outs).
    /// </summary>
    public sealed class ParachuteCanopyView : MonoBehaviour
    {
        public const int MaxCanopies = 3;

        [SerializeField] CanopyView[] _drogues = new CanopyView[0];
        [SerializeField] CanopyView[] _mains = new CanopyView[0];
        [Tooltip("Sets of this nominal diameter and smaller draw the drogue look, m.")]
        [SerializeField] float _drogueUpTo = 8f;

        CanopyLook _look = (CanopyLook)(-1);
        int _count = -1;
        bool _drogue;
        Color _sunlight = new Color(100000f, 100000f, 100000f, 0f);

        /// <summary>The sunlight on the cloth, lux per channel (what it transmits glows on its shaded side).</summary>
        public void SetSunlight(Color lux)
        {
            _sunlight = lux;
        }

        /// <summary>
        /// Places the set: canopies of <paramref name="count"/> from <paramref name="attach"/> (scene) trailing along <paramref name="trail"/>
        /// (unit, scene: down the airflow), each of nominal diameter <paramref name="nominalDiameter"/> m (it picks the drogue or the main look
        /// and scales it), opened to <paramref name="inflation"/> (0 streamer … 1 full: Core's drag area over its full), in <paramref name="look"/>.
        /// </summary>
        public void SetPose(Vector3 attach, Vector3 trail, int count, float nominalDiameter, float inflation, CanopyLook look)
        {
            bool drogue = _drogues.Length > 0 && (_mains.Length == 0 || nominalDiameter <= _drogueUpTo);
            CanopyView[] shown = drogue ? _drogues : _mains;
            count = Mathf.Clamp(count, 0, Mathf.Min(MaxCanopies, shown.Length));
            if (look != _look || count != _count || drogue != _drogue)
            {
                _look = look;
                _count = count;
                _drogue = drogue;
                Show(_drogues, drogue && look != CanopyLook.Hidden ? count : 0);
                Show(_mains, !drogue && look != CanopyLook.Hidden ? count : 0);
            }

            if (look == CanopyLook.Hidden)
            {
                return;
            }

            Vector3 side = Vector3.Cross(trail, Mathf.Abs(trail.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (int i = 0; i < count; i++)
            {
                CanopyView canopy = shown[i];
                // The set's canopies splay apart about the riser line (a cluster's canopies push each other off-axis).
                float scale = nominalDiameter / Mathf.Max(0.1f, canopy.NominalDiameter);
                // The cluster's canopies splay about half a canopy's width apart at its distance (≈ 1.5 D0 out).
                float splay = count > 1 ? Mathf.Atan2(0.55f * 0.7f * inflation, 1.5f) * Mathf.Rad2Deg : 0f;
                Quaternion around = Quaternion.AngleAxis(360f * i / Mathf.Max(1, count), trail);
                Vector3 axis = Quaternion.AngleAxis(splay, around * side) * trail;
                canopy.SetPose(attach, axis);
                canopy.SetScale(scale);
                canopy.SetInflation(look == CanopyLook.Torn ? Mathf.Min(inflation, 0.7f) : inflation);
                canopy.SetReef(look == CanopyLook.Reefed ? 0.35f : 1f);
                canopy.SetTorn(look == CanopyLook.Torn);
                canopy.SetPhase(0.31f * i);
                canopy.SetSunlight(_sunlight);
            }
        }

        static void Show(CanopyView[] canopies, int count)
        {
            for (int i = 0; i < canopies.Length; i++)
            {
                canopies[i].SetVisible(i < count);
            }
        }

#if UNITY_EDITOR
        /// <summary>Content builder only: the set's canopies (drogue and main looks) and where the drogue look ends.</summary>
        public void EditorAuthor(CanopyView[] drogues, CanopyView[] mains, float drogueUpTo)
        {
            _drogues = drogues;
            _mains = mains;
            _drogueUpTo = drogueUpTo;
        }
#endif
    }
}
