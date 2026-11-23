using UnityEngine;

namespace Spatium.Gameplay.Recovery
{
    /// <summary>
    /// One parachute canopy's look (passive, rules §6; Sprint 5 T7): the parachute set view (Vehicles/ParachuteCanopyView, posed by T5's ParachutesPresenter) holds one per canopy: a generated
    /// ringsail mesh (drogue: conical ribbon proportions, main: ringsail) drawn by Spatium/FX/Canopy (a fork of HDRP Lit;
    /// tools/art/fork-lit-shader.py), and its suspension lines and riser drawn by Spatium/FX/Cord (T10: never narrower than a pixel and
    /// a half, faded by their true coverage, so they never shimmer); both vertex stages shape them from the setters below — no cloth
    /// simulation:
    /// <list type="bullet">
    /// <item><see cref="SetInflation"/> 0 (a streamer just out of the bag) … 1 (full dome); the crown fills before the mouth;</item>
    /// <item><see cref="SetReef"/>: the mouth held to a fraction of its full radius (reefed) … 1 (disreefed);</item>
    /// <item><see cref="SetTorn"/>: a seeded third of the gores blown out, the dome sagging;</item>
    /// <item>breathing (a slow pulse of the skirt) and, through <see cref="SetPose"/>, any swing or coning the presenter gives it.</item>
    /// </list>
    /// Its origin is the risers' confluence; its +Y the axis toward the canopy. <see cref="SetSunlight"/> gives the cloth the sunlight it
    /// transmits (it glows against the Sun). Built by EntryLookContentBuilder (addressable <c>FX/CanopyDrogue</c>, <c>FX/CanopyMain</c>).
    /// </summary>
    public sealed class CanopyView : MonoBehaviour
    {
        static readonly int InflationId = Shader.PropertyToID("_CanopyInflation");
        static readonly int ReefId = Shader.PropertyToID("_CanopyReef");
        static readonly int TornId = Shader.PropertyToID("_CanopyTorn");
        static readonly int PhaseId = Shader.PropertyToID("_CanopyPhase");
        static readonly int SunlightId = Shader.PropertyToID("_CanopySunlight");

        [SerializeField] Renderer _renderer;
        [Tooltip("Its suspension lines and riser (Spatium/FX/Cord: moved with the cloth, anti-aliased).")]
        [SerializeField] Renderer _cords;
        [Tooltip("The canopy's nominal diameter D0 the mesh is authored at, m.")]
        [SerializeField] float _nominalDiameter = 21.3f;

        MaterialPropertyBlock _block;
        float _inflation = 1f, _reef = 1f, _torn, _phase;
        Color _sunlight = new Color(100000f, 100000f, 100000f, 0f);
        bool _dirty = true;

        public float NominalDiameter => _nominalDiameter;

        public void SetVisible(bool visible)
        {
            if (_renderer.enabled != visible)
            {
                _renderer.enabled = visible;
                _cords.enabled = visible;
            }
        }

        /// <summary>The confluence (scene) and the canopy's axis from it (scene unit vector, toward the canopy; up under a descending load).</summary>
        public void SetPose(Vector3 confluence, Vector3 axis)
        {
            Vector3 across = Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right;
            transform.SetPositionAndRotation(confluence, Quaternion.LookRotation(Vector3.Cross(across, axis), axis));
        }

        /// <summary>A uniform scale on the authored canopy (a set's canopies differ slightly; 1 = as authored).</summary>
        public void SetScale(float scale)
        {
            transform.localScale = new Vector3(scale, scale, scale);
        }

        /// <summary>How far open, 0 (streamer) … 1 (full) — the set's drag area over its full drag area.</summary>
        public void SetInflation(float inflation)
        {
            Set(ref _inflation, Mathf.Clamp01(inflation));
        }

        /// <summary>The reefed mouth's share of the full radius (1 = disreefed).</summary>
        public void SetReef(float reef)
        {
            Set(ref _reef, Mathf.Clamp01(reef));
        }

        public void SetTorn(bool torn)
        {
            Set(ref _torn, torn ? 1f : 0f);
        }

        /// <summary>The canopy's own breathing phase (0..1): each canopy of a cluster at its own.</summary>
        public void SetPhase(float phase)
        {
            Set(ref _phase, phase);
        }

        /// <summary>The sunlight on the cloth, lux per channel (what it transmits glows on its shaded side).</summary>
        public void SetSunlight(Color lux)
        {
            if (lux != _sunlight)
            {
                _sunlight = lux;
                _dirty = true;
            }

            Apply();
        }

        void Set(ref float field, float value)
        {
            if (field != value)
            {
                field = value;
                _dirty = true;
            }

            Apply();
        }

        void Apply()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(InflationId, _inflation);
            _block.SetFloat(ReefId, _reef);
            _block.SetFloat(TornId, _torn);
            _block.SetFloat(PhaseId, _phase);
            _block.SetVector(SunlightId, _sunlight);
            _renderer.SetPropertyBlock(_block);
            _cords.SetPropertyBlock(_block);
        }

#if UNITY_EDITOR
        public void EditorAuthor(Renderer renderer, Renderer cords, float nominalDiameter)
        {
            _renderer = renderer;
            _cords = cords;
            _nominalDiameter = nominalDiameter;
        }
#endif
    }
}
