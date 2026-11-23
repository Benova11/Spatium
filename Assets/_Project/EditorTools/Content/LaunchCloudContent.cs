using System.IO;
using Spatium.Gameplay.Sites;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The launch cloud (S6 T9; split out of <see cref="LaunchSiteContentBuilder"/>), generated: the prefab (<c>FX/LaunchCloud</c>, a
    /// <see cref="LaunchCloudView"/>) — four lobe sources (particle systems in the cloud's own space, never drawn: the flame trench's
    /// mouth driving east, the deflector's other face spilling west over the apron, the boil round the mount, the column under a
    /// climbing vehicle), the volume's box with Spatium/FX/LaunchCloud and the compute pass that rebuilds its volumes — and the billow
    /// noise the march erodes it with (a tileable 3-D texture of inverted Worley octaves: round, cauliflower bumps; from an integer
    /// hash, no engine random). Rewritten each content build.
    /// </summary>
    static class LaunchCloudContent
    {
        const string PrefabPath = "Assets/_Project/Prefabs/FX/LaunchCloud.prefab";
        const string MaterialPath = "Assets/_Project/Art/FX/LaunchCloud.mat";
        const string NoisePath = "Assets/_Project/Art/FX/Generated/LaunchCloudBillows.asset";
        const string ComputePath = "Assets/_Project/Art/Shaders/LaunchCloud.compute";
        const int NoiseSize = 64;

        public static void Build(string address)
        {
            Material material = CloudMaterial();
            var root = new GameObject("LaunchCloud");
            try
            {
                // The trench's mouth: the exhaust and steam driven east along the ground at tens of metres a second, slowing fast,
                // swelling and rising as it cools.
                ParticleSystem trench = Lobes(root.transform, "Trench", 520, lifetime: new ParticleSystem.MinMaxCurve(40f, 58f),
                    speed: new ParticleSystem.MinMaxCurve(40f, 70f), diameter: new ParticleSystem.MinMaxCurve(60f, 90f), grow: 3.6f, rise: 4.5f);
                ParticleSystem.ShapeModule trenchShape = trench.shape;
                trenchShape.shapeType = ParticleSystemShapeType.Box;
                trenchShape.scale = new Vector3(18f, 6f, 2f);
                trenchShape.rotation = new Vector3(0f, 90f, 0f);
                trenchShape.randomDirectionAmount = 0.08f;

                // The deflector's other face: a lower, slower bank spilling west over the apron.
                ParticleSystem spill = Lobes(root.transform, "Spill", 180, lifetime: new ParticleSystem.MinMaxCurve(34f, 48f),
                    speed: new ParticleSystem.MinMaxCurve(22f, 40f), diameter: new ParticleSystem.MinMaxCurve(50f, 75f), grow: 3.2f, rise: 4f);
                ParticleSystem.ShapeModule spillShape = spill.shape;
                spillShape.shapeType = ParticleSystemShapeType.Box;
                spillShape.scale = new Vector3(24f, 4f, 2f);
                spillShape.rotation = new Vector3(0f, -90f, 0f);
                spillShape.randomDirectionAmount = 0.2f;

                // The mount: steam bursting up and out round the table as the deluge meets the exhaust.
                ParticleSystem mount = Lobes(root.transform, "Mount", 160, lifetime: new ParticleSystem.MinMaxCurve(28f, 40f),
                    speed: new ParticleSystem.MinMaxCurve(8f, 20f), diameter: new ParticleSystem.MinMaxCurve(45f, 65f), grow: 3.2f, rise: 7f);
                ParticleSystem.ShapeModule ring = mount.shape;
                ring.shapeType = ParticleSystemShapeType.Circle;
                ring.radius = 12f;
                ring.radiusThickness = 0.2f;
                ring.rotation = new Vector3(-90f, 0f, 0f);
                ring.randomDirectionAmount = 0.25f;

                // The column: the cooled exhaust left hanging under the climbing vehicle, slowly spreading.
                ParticleSystem column = Lobes(root.transform, "Column", 180, lifetime: new ParticleSystem.MinMaxCurve(55f, 75f),
                    speed: new ParticleSystem.MinMaxCurve(0f, 3f), diameter: new ParticleSystem.MinMaxCurve(40f, 55f), grow: 2.6f, rise: 0.6f);
                ParticleSystem.ShapeModule columnShape = column.shape;
                columnShape.shapeType = ParticleSystemShapeType.Sphere;
                columnShape.radius = 8f;

                var volumeObject = new GameObject("Volume");
                volumeObject.transform.SetParent(root.transform, false);
                volumeObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var volume = volumeObject.AddComponent<MeshRenderer>();
                volume.sharedMaterial = material;
                volume.shadowCastingMode = ShadowCastingMode.Off;
                volume.receiveShadows = false;
                volume.lightProbeUsage = LightProbeUsage.Off;
                volume.reflectionProbeUsage = ReflectionProbeUsage.Off;

                var view = root.AddComponent<LaunchCloudView>();
                ContentUtil.Write(view, ("_trench", trench), ("_spill", spill), ("_mount", mount), ("_column", column), ("_volume", volume),
                    ("_compute", AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath)));
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_fullRates").vector4Value = new Vector4(40f, 14f, 14f, 10f);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath)!);
                ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, PrefabPath), address);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static ParticleSystem Lobes(Transform root, string name, int max, ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve speed,
            ParticleSystem.MinMaxCurve diameter, float grow, float rise)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var particles = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            // In the cloud's own space: the bank stays on the ground through the floating origin's moves, and the column's source can
            // move with the vehicle while its billows stay where they formed.
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.customSimulationSpace = root;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = max;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = diameter;
            main.startColor = Color.white;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.08f, 1.0f),
                new Keyframe(0.4f, 0.6f * grow), new Keyframe(1f, grow)));

            // Drag: the jet slows within seconds; the billows then roll on slowly.
            ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.1f;
            drag.limit = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 80f), new Keyframe(0.12f, 12f), new Keyframe(0.4f, 4f),
                new Keyframe(1f, 2.5f)));

            // The wind (LaunchCloudView.SetWind) and the cooling steam's slow rise, in the cloud's axes.
            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            // All three in curve mode (a module whose axes mix modes is switched off): x and z flat, scaled by the wind.
            var flat = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f));
            velocity.x = new ParticleSystem.MinMaxCurve(0f, flat);
            velocity.y = new ParticleSystem.MinMaxCurve(rise, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 0.15f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0.7f)));
            velocity.z = new ParticleSystem.MinMaxCurve(0f, flat);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        static Material CloudMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.shader.name != "Spatium/FX/LaunchCloud")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(MaterialPath);
                }

                material = new Material(Shader.Find("Spatium/FX/LaunchCloud"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetTexture("_Noise", BillowNoise());
            material.SetFloat("_Steps", 96f);
            material.SetFloat("_Extinction", 0.06f);
            material.SetFloat("_DensityGain", 3.0f);
            material.SetFloat("_Erosion", 0.62f);
            material.SetFloat("_BillowScale", 160f);
            material.SetFloat("_FineScale", 55f);
            // Linear albedos as vectors (no colour-space conversion): white steam, the young exhaust a warm grey.
            material.SetVector("_Albedo", new Vector4(0.96f, 0.955f, 0.95f, 1f));
            material.SetVector("_ExhaustAlbedo", new Vector4(0.74f, 0.71f, 0.67f, 1f));
            material.SetFloat("_MultiScatter", 3.2f);
            material.SetFloat("_FoldShade", 0.6f);
            material.SetFloat("_PlumeSoftening", 18f);
            material.SetFloat("_Turbulence", 0.004f);
            // The box and the volumes are the view's, per renderer (a property block): nothing of a session's lives in the asset.
            material.SetVector("_BoxMin", Vector4.zero);
            material.SetVector("_BoxSize", Vector4.one);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>R: three octaves of inverted Worley from 4 cells a tile; G: from 8. Tileable.</summary>
        internal static Texture3D BillowNoise()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture3D>(NoisePath);
            if (texture != null && texture.width == NoiseSize)
            {
                return texture;
            }

            if (texture != null)
            {
                AssetDatabase.DeleteAsset(NoisePath);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(NoisePath)!);
            texture = new Texture3D(NoiseSize, NoiseSize, NoiseSize, TextureFormat.RGBA32, true);
            float[] coarse = Billows(4, 3, 101u);
            float[] fine = Billows(8, 3, 211u);
            var pixels = new Color32[coarse.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32((byte)Mathf.RoundToInt(255f * coarse[i]), (byte)Mathf.RoundToInt(255f * fine[i]), 128, 255);
            }

            texture.SetPixels32(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.Apply(true);
            AssetDatabase.CreateAsset(texture, NoisePath);
            return texture;
        }

        static float[] Billows(int baseCells, int octaves, uint seed)
        {
            var values = new float[NoiseSize * NoiseSize * NoiseSize];
            float amplitude = 1f, total = 0f;
            int cells = baseCells;
            for (int o = 0; o < octaves; o++, cells *= 2, amplitude *= 0.45f)
            {
                total += amplitude;
                float cell = NoiseSize / (float)cells;
                for (int z = 0; z < NoiseSize; z++)
                {
                    for (int y = 0; y < NoiseSize; y++)
                    {
                        for (int x = 0; x < NoiseSize; x++)
                        {
                            float f1 = Worley((x + 0.5f) / cell, (y + 0.5f) / cell, (z + 0.5f) / cell, cells, seed + (uint)o * 977u);
                            values[(z * NoiseSize + y) * NoiseSize + x] += amplitude * (1f - Mathf.Clamp01(f1 / 0.9f));
                        }
                    }
                }
            }

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < values.Length; i++)
            {
                min = Mathf.Min(min, values[i]);
                max = Mathf.Max(max, values[i]);
            }

            for (int i = 0; i < values.Length; i++)
            {
                values[i] = (values[i] - min) / Mathf.Max(1e-6f, max - min);
            }

            return values;
        }

        /// <summary>The distance to the nearest feature point (one per cell, periodic in <paramref name="period"/> cells), in cells.</summary>
        static float Worley(float x, float y, float z, int period, uint seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float best = 9f;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int cx = ix + dx, cy = iy + dy, cz = iz + dz;
                        uint h = Hash((uint)((cx % period + period) % period), (uint)((cy % period + period) % period), (uint)((cz % period + period) % period), seed);
                        float px = cx + (h & 1023u) / 1023f;
                        float py = cy + ((h >> 10) & 1023u) / 1023f;
                        float pz = cz + ((h >> 20) & 1023u) / 1023f;
                        float d = (px - x) * (px - x) + (py - y) * (py - y) + (pz - z) * (pz - z);
                        best = Mathf.Min(best, d);
                    }
                }
            }

            return Mathf.Sqrt(best);
        }

        static uint Hash(uint x, uint y, uint z, uint seed)
        {
            unchecked
            {
                uint h = x * 1597334677u ^ y * 3812015801u ^ z * 2798796415u ^ seed * 2654435761u;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
