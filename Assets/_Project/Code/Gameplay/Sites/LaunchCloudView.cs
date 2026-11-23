using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.Gameplay.Sites
{
    /// <summary>
    /// The launch cloud (S6 T9; Spatium/FX/LaunchCloud): one continuous bank of deluge steam and exhaust, ray-marched in a box round the
    /// pad. Its shape comes from lobes — billows thrown east out of the flame trench's mouth, west over the apron by the deflector's other
    /// face, up round the mount, and along the column the vehicle leaves while it climbs — simulated by particle systems in the cloud's own
    /// space (never drawn as particles) and rebuilt each frame into 3-D volumes by a compute pass (LaunchCloud.compute: the coarse density
    /// and the light reaching each voxel from the Sun, the plume and the sky). Passive: where the trench
    /// runs, how hard each source is fed, where the column's source is, the wind, and the light (in the scene) are set on it.
    /// </summary>
    public sealed class LaunchCloudView : MonoBehaviour
    {
        static readonly int LobesId = Shader.PropertyToID("_Lobes");
        static readonly int LobeCountId = Shader.PropertyToID("_LobeCount");
        static readonly int BoxMinId = Shader.PropertyToID("_BoxMin");
        static readonly int BoxSizeId = Shader.PropertyToID("_BoxSize");
        static readonly int ResolutionId = Shader.PropertyToID("_Resolution");
        static readonly int DensityOutId = Shader.PropertyToID("_DensityOut");
        static readonly int LightOutId = Shader.PropertyToID("_LightOut");
        static readonly int DensityId = Shader.PropertyToID("_Density");
        static readonly int LightId = Shader.PropertyToID("_Light");
        static readonly int SunLocalId = Shader.PropertyToID("_SunLocal");
        static readonly int PlumeLocalId = Shader.PropertyToID("_PlumeLocal");
        static readonly int ExtinctionId = Shader.PropertyToID("_Extinction");

        const int MaxLobes = 1040;

        [SerializeField] ParticleSystem _trench;
        [SerializeField] ParticleSystem _spill;
        [SerializeField] ParticleSystem _mount;
        [SerializeField] ParticleSystem _column;
        [Tooltip("Full emission rates, lobes per second: trench, apron spill, mount, column.")]
        [SerializeField] Vector4 _fullRates = new Vector4(40f, 14f, 14f, 10f);
        [SerializeField] MeshRenderer _volume;
        [SerializeField] ComputeShader _compute;
        [Tooltip("The volume's box in the cloud's space: minimum corner and size, m.")]
        [SerializeField] Vector3 _boxMin = new Vector3(-600f, -12f, -650f);
        [SerializeField] Vector3 _boxSize = new Vector3(1800f, 560f, 1300f);
        [Tooltip("Voxels along x, y, z.")]
        [SerializeField] Vector3Int _resolution = new Vector3Int(96, 36, 72);
        [Tooltip("The light march's extinction as a share of the material's (_Extinction): the coarse field it marches is denser than the eroded one drawn.")]
        [SerializeField] float _lightExtinctionShare = 0.85f;
        [Tooltip("Heat of each source's billows (0 cooled steam … 1 young exhaust): trench, apron spill, mount, column.")]
        [SerializeField] Vector4 _heat = new Vector4(1f, 1f, 1f, 0f);
        [Tooltip("A billow's opacity over its life: fully formed by this fraction of it, fading from this fraction to the end.")]
        [SerializeField] Vector2 _envelope = new Vector2(0.04f, 0.72f);
        [Tooltip("A billow rests on the ground no lower than this share of its radius above it.")]
        [SerializeField] float _groundRest = 0.3f;

        readonly ParticleSystem[] _systems = new ParticleSystem[4];
        ParticleSystem.Particle[] _particles;
        Vector4[] _lobes;
        ComputeBuffer _lobeBuffer;
        RenderTexture _density, _light;
        int _splat, _lightKernel;
        MaterialPropertyBlock _block;
        int[] _resolutionInts;
        float _lightExtinction;
        Vector3 _sunScene = Vector3.up;
        Vector3 _plumeScene;
        bool _plume;
        bool _ready;

        void Awake()
        {
            _systems[0] = _trench;
            _systems[1] = _spill;
            _systems[2] = _mount;
            _systems[3] = _column;
            int capacity = 0;
            for (int i = 0; i < _systems.Length; i++)
            {
                capacity = Mathf.Max(capacity, _systems[i].main.maxParticles);
            }

            _particles = new ParticleSystem.Particle[capacity];
            _lobes = new Vector4[MaxLobes * 2];
            _lobeBuffer = new ComputeBuffer(MaxLobes, 32);
            _density = Volume("LaunchCloud Density");
            _light = Volume("LaunchCloud Light");
            _splat = _compute.FindKernel("Splat");
            _lightKernel = _compute.FindKernel("Light");

            Transform box = _volume.transform;
            box.localPosition = _boxMin + 0.5f * _boxSize;
            box.localRotation = Quaternion.identity;
            box.localScale = _boxSize;
            // The runtime volumes go on the renderer, never into the shared material asset.
            _block = new MaterialPropertyBlock();
            _block.SetTexture(DensityId, _density);
            _block.SetTexture(LightId, _light);
            _block.SetVector(BoxMinId, _boxMin);
            _block.SetVector(BoxSizeId, _boxSize);
            _volume.SetPropertyBlock(_block);
            _resolutionInts = new[] { _resolution.x, _resolution.y, _resolution.z };
            _lightExtinction = _volume.sharedMaterial.GetFloat(ExtinctionId) * _lightExtinctionShare;
            _volume.enabled = false;
            _ready = true;
        }

        void OnDestroy()
        {
            _lobeBuffer?.Release();
            Release(_density);
            Release(_light);
        }

        /// <summary>Fits the sources to the pad set: the trench's mouth at the apron's +x edge, its width and depth; the mount's deck height.</summary>
        public void Place(float apronHalfSize, float trenchHalfWidth, float trenchDepth, float deckHeight)
        {
            Transform trench = _trench.transform;
            trench.localPosition = new Vector3(apronHalfSize + 2f, -trenchDepth * 0.45f, 0f);
            ParticleSystem.ShapeModule shape = _trench.shape;
            // The box emits along its +z, turned to +x (east): its x spans the trench across, its y the depth.
            shape.scale = new Vector3(trenchHalfWidth * 2f, trenchDepth * 0.8f, 2f);

            // The deflector's other face spills over the apron's west half, low.
            _spill.transform.localPosition = new Vector3(-0.25f * apronHalfSize, Mathf.Max(2f, 0.3f * deckHeight), 0f);
            ParticleSystem.ShapeModule spill = _spill.shape;
            spill.scale = new Vector3(Mathf.Max(12f, trenchHalfWidth * 3f), 4f, 2f);

            _mount.transform.localPosition = new Vector3(0f, deckHeight * 0.5f, 0f);
            ParticleSystem.ShapeModule ring = _mount.shape;
            ring.radius = Mathf.Max(6f, trenchHalfWidth * 1.4f);
        }

        /// <summary>How hard the trench (and the apron spill with it), the mount and the column are fed (0–1); the column's source in the cloud's space.</summary>
        public void SetEmission(float trench, float mount, float column, Vector3 columnSource)
        {
            SetRate(_trench, _fullRates.x * trench);
            SetRate(_spill, _fullRates.y * trench);
            SetRate(_mount, _fullRates.z * mount);
            SetRate(_column, _fullRates.w * column);
            _column.transform.localPosition = columnSource;
        }

        /// <summary>The wind over the pad, in the site's axes (x east, z north), m/s.</summary>
        public void SetWind(Vector3 wind)
        {
            for (int i = 0; i < _systems.Length; i++)
            {
                ParticleSystem.VelocityOverLifetimeModule velocity = _systems[i].velocityOverLifetime;
                velocity.xMultiplier = wind.x;
                velocity.zMultiplier = wind.z;
            }
        }

        /// <summary>The light the volume is marched for: the direction to the Sun (scene) and the brightest plume's place (scene; off when <paramref name="burning"/> is false).</summary>
        public void SetLight(Vector3 toSun, Vector3 plumePosition, bool burning)
        {
            _sunScene = toSun;
            _plumeScene = plumePosition;
            _plume = burning;
        }

        /// <summary>Rebuilds the volumes from the live lobes (once a frame, after the sources and the light are set); hides the box while there is no cloud.</summary>
        public void Refresh()
        {
            if (!_ready)
            {
                return;
            }

            int count = 0;
            for (int s = 0; s < _systems.Length && count < MaxLobes; s++)
            {
                ParticleSystem system = _systems[s];
                int live = system.GetParticles(_particles);
                for (int i = 0; i < live && count < MaxLobes; i++)
                {
                    ParticleSystem.Particle p = _particles[i];
                    float life = Mathf.Max(p.startLifetime, 1e-3f);
                    float age = 1f - p.remainingLifetime / life;
                    float opacity = Mathf.SmoothStep(0f, 1f, age / _envelope.x) * (1f - Mathf.SmoothStep(0f, 1f, (age - _envelope.y) / (1f - _envelope.y)));
                    Vector3 c = p.position;
                    float radius = 0.5f * p.GetCurrentSize(system);
                    // A billow rolls along the ground, it does not sink into it.
                    c.y = Mathf.Max(c.y, _groundRest * radius);
                    _lobes[2 * count] = new Vector4(c.x, c.y, c.z, radius);
                    _lobes[2 * count + 1] = new Vector4(opacity * p.GetCurrentColor(system).a / 255f, age, (p.randomSeed & 0xffff) / 65536f, _heat[s]);
                    count++;
                }
            }

            LobeCount = count;
            bool visible = count > 0;
            if (_volume.enabled != visible)
            {
                _volume.enabled = visible;
            }

            if (!visible)
            {
                return;
            }

            _lobeBuffer.SetData(_lobes, 0, 0, 2 * count);
            ComputeShader cs = _compute;
            cs.SetInt(LobeCountId, count);
            cs.SetVector(BoxMinId, _boxMin);
            cs.SetVector(BoxSizeId, _boxSize);
            cs.SetInts(ResolutionId, _resolutionInts);
            cs.SetBuffer(_splat, LobesId, _lobeBuffer);
            cs.SetTexture(_splat, DensityOutId, _density);
            int gx = (_resolution.x + 3) / 4, gy = (_resolution.y + 3) / 4, gz = (_resolution.z + 3) / 4;
            cs.Dispatch(_splat, gx, gy, gz);

            Vector3 sun = transform.InverseTransformDirection(_sunScene).normalized;
            Vector3 plume = transform.InverseTransformPoint(_plumeScene);
            cs.SetVector(SunLocalId, sun);
            cs.SetVector(PlumeLocalId, new Vector4(plume.x, plume.y, plume.z, _plume ? 1f : 0f));
            cs.SetFloat(ExtinctionId, _lightExtinction);
            cs.SetTexture(_lightKernel, DensityId, _density);
            cs.SetTexture(_lightKernel, LightOutId, _light);
            cs.Dispatch(_lightKernel, gx, gy, gz);
        }

        /// <summary>The live lobes last rebuilt (diagnostics).</summary>
        public int LobeCount { get; private set; }

        public void Clear()
        {
            for (int i = 0; i < _systems.Length; i++)
            {
                _systems[i].Clear();
            }
        }

        static void SetRate(ParticleSystem system, float rate)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;
        }

        RenderTexture Volume(string name)
        {
            var texture = new RenderTexture(_resolution.x, _resolution.y, 0, RenderTextureFormat.ARGBHalf)
            {
                name = name,
                dimension = TextureDimension.Tex3D,
                volumeDepth = _resolution.z,
                enableRandomWrite = true,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.Create();
            return texture;
        }

        static void Release(RenderTexture texture)
        {
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }
        }
    }
}
