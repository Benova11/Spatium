using System.Collections.Generic;
using System.IO;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Entry;
using Spatium.Gameplay.Recovery;
using Spatium.Gameplay.Sea;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The look of coming home (Sprint 5 T7), all generated — nothing is made by hand in the editor:
    /// <list type="bullet">
    /// <item>the entry plasma prefab (<c>FX/EntryEffects</c>, <see cref="EntryEffectsView"/>): the shock-layer shell and the wake cone
    /// (generated meshes, Spatium/FX/Plasma), ablation sparks (a particle system, Spatium/FX/Glow), the plasma's point light;</item>
    /// <item>the splash prefab (<c>FX/Splash</c>, <see cref="SplashView"/>): droplet column, spray mist, foam ring;</item>
    /// <item>the ocean surface prefab (<c>FX/Ocean</c>, <see cref="OceanSurfaceView"/>): a polar grid reaching past any horizon it is
    /// drawn under, Spatium/Water/Ocean (transparent, specular-colour; the Earth's day map tells it where the sea is);</item>
    /// <item>the parachute set (<c>FX/Parachute</c>, <see cref="Spatium.Gameplay.Vehicles.ParachuteCanopyView"/> holding three drogue and three main
    /// <see cref="CanopyView"/>s): ringsail meshes with
    /// their suspension lines and risers, Spatium/FX/Canopy;</item>
    /// <item>the tunables (<see cref="EntryEffectsSettings"/>, <see cref="OceanSettings"/>) and the effects' addresses.</item>
    /// </list>
    /// Runs after the art import (the puff texture) and the universe (the Earth's sky material). Meshes and materials are rewritten each run.
    /// </summary>
    public static class EntryLookContentBuilder
    {
        const string FxRoot = "Assets/_Project/Art/FX";
        const string Folder = FxRoot + "/Return";
        const string PrefabRoot = "Assets/_Project/Prefabs/FX";
        public const string EntrySettingsPath = "Assets/_Project/ScriptableObjects/Config/EntryEffectsSettings.asset";
        public const string OceanSettingsPath = "Assets/_Project/ScriptableObjects/Config/OceanSettings.asset";
        const string EntryAddress = "FX/EntryEffects", SplashAddress = "FX/Splash", OceanAddress = "FX/Ocean";
        public const string ParachuteAddress = "FX/Parachute";

        /// <summary>The plasma meshes are authored for this vehicle radius, m (the capsule's 1.25 m shield).</summary>
        const float AuthoredRadius = 1.25f;

        /// <summary>The ocean grid: segments round, the innermost ring's spacing (m), its reach (m).</summary>
        const int OceanSegments = 128;
        const float OceanInner = 0.35f;
        const float OceanReach = 600000f;

        [MenuItem("Spatium/Content/Build entry look")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(PrefabRoot);
            ContentUtil.LoadOrCreateSettings<EntryEffectsSettings>(EntrySettingsPath);
            ContentUtil.LoadOrCreateSettings<OceanSettings>(OceanSettingsPath);
            var puff = AssetDatabase.LoadAssetAtPath<Texture2D>(FxRoot + "/puff.png");

            BuildEntryEffects(puff);
            SplashContent.Build(Folder, puff, root => SavePrefab(root, "Splash", SplashAddress));
            BuildOcean();
            BuildParachuteSet();

            var effects = AssetDatabase.LoadAssetAtPath<VehicleEffectsAsset>(ArtImportBuilder.VehicleEffectsPath);
            effects.EditorAuthorReturn(EntryAddress, SplashAddress, OceanAddress, ParachuteAddress);
            EditorUtility.SetDirty(effects);
            AssetDatabase.SaveAssets();
            Debug.Log("[EntryLookContentBuilder] Entry plasma, splash, ocean and canopies built.");
        }

        // ---- entry plasma -------------------------------------------------------------------------------------------------------

        static void BuildEntryEffects(Texture2D puff)
        {
            Texture3D noise = PlasmaVolumeContent.Noise($"{Folder}/PlasmaNoise.asset");
            Material shock = Plasma("PlasmaShock", wake: false, noise);
            Material wake = Plasma("PlasmaWake", wake: true, noise);
            Material spark = Glow("Spark", puff, 6.0e4f);
            Mesh shockMesh = SaveMesh(PlasmaVolumeContent.ShockProxy(AuthoredRadius), "PlasmaShock");
            // The longest wake at the smallest vehicle the view scales the volumes to (a 0.5 m radius).
            Mesh wakeMesh = SaveMesh(PlasmaVolumeContent.WakeProxy(AuthoredRadius, 1200f), "PlasmaWake");

            var root = new GameObject("EntryEffects");
            try
            {
                var view = root.AddComponent<EntryEffectsView>();
                MeshRenderer shockRenderer = MeshChild(root.transform, "Shock", shockMesh, shock, Vector3.zero);
                // The wake's volume starts just aft of the stagnation point (the shader places it from its unit frame).
                MeshRenderer wakeRenderer = MeshChild(root.transform, "Wake", wakeMesh, wake, Vector3.zero);

                var sparkObject = new GameObject("Sparks");
                sparkObject.transform.SetParent(root.transform, false);
                var particles = sparkObject.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.maxParticles = 900;
                // Embers: short-lived char flecks torn off the shoulder, white-yellow when shed, cooling to orange and red as they go.
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.32f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(150f, 350f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
                main.startColor = Color.white;
                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 0f;
                // Shed off the shoulder ring, streaming downstream (+Y), spreading a little.
                ParticleSystem.ShapeModule shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 7f;
                shape.radius = 1.02f * AuthoredRadius;
                shape.radiusThickness = 0.12f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                shape.position = new Vector3(0f, 0.3f * AuthoredRadius, 0f);
                // Tumbling in the turbulent wake.
                ParticleSystem.NoiseModule turbulence = particles.noise;
                turbulence.enabled = true;
                turbulence.strength = 6f;
                turbulence.frequency = 0.6f;
                turbulence.scrollSpeed = 2f;
                turbulence.quality = ParticleSystemNoiseQuality.Low;
                ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[]
                    {
                        new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.25f), 0.35f),
                        new GradientColorKey(new Color(0.9f, 0.28f, 0.08f), 1f),
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                var sparkRenderer = sparkObject.GetComponent<ParticleSystemRenderer>();
                sparkRenderer.sharedMaterial = spark;
                // Short streaks (the motion blur of a fleck at a few hundred m/s over a frame), never long lines.
                sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                sparkRenderer.velocityScale = 0.0016f;
                sparkRenderer.lengthScale = 1.2f;
                sparkRenderer.maxParticleSize = 0.02f;
                sparkRenderer.shadowCastingMode = ShadowCastingMode.Off;

                var lightObject = new GameObject("Plasma Light");
                lightObject.transform.SetParent(root.transform, false);
                lightObject.transform.localPosition = new Vector3(0f, -0.4f * AuthoredRadius, 0f);
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                var data = lightObject.AddComponent<HDAdditionalLightData>();
                HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
                light.type = LightType.Point;
                light.lightUnit = LightUnit.Lumen;
                light.useColorTemperature = false;
                light.range = 60f;
                light.intensity = 0f;
                light.enabled = false;
                data.EnableShadows(false);

                ContentUtil.Write(view, ("_shock", shockRenderer), ("_wake", wakeRenderer), ("_sparks", particles), ("_sparkRenderer", sparkRenderer),
                    ("_light", light), ("_authoredRadius", AuthoredRadius));
                SavePrefab(root, "EntryEffects", EntryAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static Material Plasma(string name, bool wake, Texture3D noise)
        {
            Material material = LoadOrCreateMaterial($"{Folder}/{name}.mat", "Spatium/FX/Plasma");
            material.SetFloat("_Wake", wake ? 1f : 0f);
            material.SetFloat("_Radius", AuthoredRadius);
            material.SetTexture("_Noise", noise);
            // The wake's turbulence needs more samples along its longer chords; the shock's smooth layer fewer.
            material.SetFloat("_Steps", wake ? 40f : 24f);
            material.SetFloat("_SphereCentre", PlasmaVolumeContent.SphereCentre);
            material.SetFloat("_SphereRadius", PlasmaVolumeContent.SphereRadius);
            material.SetFloat("_ConeA", PlasmaVolumeContent.ConeA);
            material.SetFloat("_ConeB", PlasmaVolumeContent.ConeB);
            material.SetFloat("_Start", PlasmaVolumeContent.ConeStart);
            material.SetFloat("_Flow", 0.6f);
            material.SetFloat("_Intensity", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Glow(string name, Texture2D puff, float radiance)
        {
            Material material = LoadOrCreateMaterial($"{Folder}/{name}.mat", "Spatium/FX/Glow");
            material.SetTexture("_MainTex", puff);
            material.SetFloat("_Radiance", radiance);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---- ocean --------------------------------------------------------------------------------------------------------------

        static void BuildOcean()
        {
            Mesh mesh = SaveMesh(OceanMesh(), "OceanGrid");
            Material material = OceanMaterial();
            var root = new GameObject("Ocean");
            try
            {
                var view = root.AddComponent<OceanSurfaceView>();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                view.EditorAuthor(renderer, OceanReach);
                SavePrefab(root, "Ocean", OceanAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// A flat polar grid (x east, z north): rings r_i = a(gⁱ − 1) with g = 1 + 2π/segments (square-ish cells at every radius) and a
        /// set so the first ring is the innermost spacing, out to the reach. The bounds hold the sphere's drop at the rim and the swell.
        /// </summary>
        static Mesh OceanMesh()
        {
            float g = 1f + 2f * Mathf.PI / OceanSegments;
            float a = OceanInner / (g - 1f);
            var radii = new List<float> { 0f };
            for (int i = 1; radii[radii.Count - 1] < OceanReach; i++)
            {
                radii.Add(a * (Mathf.Pow(g, i) - 1f));
            }

            var vertices = new List<Vector3> { Vector3.zero };
            for (int ring = 1; ring < radii.Count; ring++)
            {
                for (int s = 0; s < OceanSegments; s++)
                {
                    float angle = s * 2f * Mathf.PI / OceanSegments;
                    vertices.Add(new Vector3(radii[ring] * Mathf.Cos(angle), 0f, radii[ring] * Mathf.Sin(angle)));
                }
            }

            var triangles = new List<int>();
            for (int s = 0; s < OceanSegments; s++)
            {
                triangles.Add(0);
                triangles.Add(1 + (s + 1) % OceanSegments);
                triangles.Add(1 + s);
            }

            for (int ring = 1; ring < radii.Count - 1; ring++)
            {
                int inner = 1 + (ring - 1) * OceanSegments, outer = inner + OceanSegments;
                for (int s = 0; s < OceanSegments; s++)
                {
                    int s1 = (s + 1) % OceanSegments;
                    triangles.Add(inner + s);
                    triangles.Add(inner + s1);
                    triangles.Add(outer + s);
                    triangles.Add(inner + s1);
                    triangles.Add(outer + s1);
                    triangles.Add(outer + s);
                }
            }

            var mesh = new Mesh { indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            var normals = new Vector3[vertices.Count];
            var tangents = new Vector4[vertices.Count];
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = Vector3.up;
                tangents[i] = new Vector4(1f, 0f, 0f, 1f);
            }

            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.SetTriangles(triangles, 0);
            float reach = radii[radii.Count - 1];
            float drop = reach * reach / (2f * 6371000f);
            mesh.bounds = new Bounds(new Vector3(0f, -0.5f * drop, 0f), new Vector3(2f * reach, drop + 40f, 2f * reach));
            return mesh;
        }

        static Material OceanMaterial()
        {
            string path = $"{Folder}/Ocean.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            // HDRP's own setup of a transparent, specular-colour Lit (keywords, passes, blend states, queue), then our fork of it.
            material.shader = Shader.Find("HDRP/Lit");
            material.SetFloat("_SurfaceType", 1f);
            material.SetFloat("_BlendMode", 0f);
            material.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            material.SetFloat("_MaterialID", 4f);
            material.SetFloat("_EnableFogOnTransparent", 1f);
            material.SetFloat("_EnableGeometricSpecularAA", 1f);
            material.SetFloat("_SpecularAAScreenSpaceVariance", 0.12f);
            material.SetFloat("_SpecularAAThreshold", 0.25f);
            material.SetFloat("_ReceivesSSRTransparent", 0f);
            material.SetColor("_BaseColor", Color.white);
            HDMaterial.ValidateMaterial(material);
            int queue = material.renderQueue;
            material.shader = Shader.Find("Spatium/Water/Ocean");
            material.renderQueue = queue;
            material.SetFloat("_OceanArcPerRadius", 2f * Mathf.PI / OceanSegments);
            material.SetFloat("_OceanInnerSpacing", OceanInner);
            material.SetFloat("_OceanMeshRadius", OceanReach);
            // Open-ocean water-leaving colour (upwelling: π·Rrs of oligotrophic water, a few per cent in the blue, little green, almost no
            // red) and the crests' greener forward scatter. Linear albedos: a material's Color is stored sRGB and linearised on upload
            // (written as it was before, (0.014, 0.07, 0.14) reached the shader as ≈ (0.001, 0.006, 0.017): a near-black sea).
            material.SetColor("_OceanDeepColor", new Color(0.0030f, 0.020f, 0.092f, 1f).gamma);
            material.SetColor("_OceanShallowColor", new Color(0.012f, 0.075f, 0.085f, 1f).gamma);
            material.SetColor("_OceanFoamColor", new Color(0.72f, 0.75f, 0.76f, 1f).gamma);
            // The short waves (generated; LEAN-filtered): tiles 8 m and 2 m (both divide the wave pattern's 8192 m tile) and the
            // whitecap patches' 64 m; RMS slopes making the Cox–Munk mean-square slope of a 7.5 m/s wind (≈ 0.04) with the swell's.
            material.SetTexture("_OceanDetail", OceanDetailContent.Build($"{Folder}/OceanDetail.asset"));
            material.SetVector("_OceanDetailTiles", new Vector4(8f, 2f, 64f, 29f));
            material.SetVector("_OceanDetailRms", new Vector4(0.12f, 0.08f, 0.07f, 0f));
            material.SetVector("_OceanDetailDrift", new Vector4(1.1f, 0.5f, 0f, 0f));
            material.SetVector("_OceanWhitecaps", new Vector4(0.62f, 0.1f, 0.35f, 0f));
            material.SetVector("_OceanScatter", new Vector4(1.25f, 0.5f, 1f, 0f));
            material.SetFloat("_OceanFoamAmount", 0.9f);
            CelestialBodyAsset earth = Earth();
            if (earth != null && earth.SkyProfile != null && earth.SkyProfile.PlanetMaterial != null)
            {
                material.SetTexture("_OceanLandMap", earth.SkyProfile.PlanetMaterial.GetTexture("_SurfaceDay"));
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static CelestialBodyAsset Earth()
        {
            var universe = AssetDatabase.LoadAssetAtPath<UniverseAsset>(UniverseContentBuilder.UniversePath);
            if (universe == null)
            {
                return null;
            }

            foreach (CelestialBodyAsset body in universe.Bodies)
            {
                if (body != null && body.Id == "earth")
                {
                    return body;
                }
            }

            return null;
        }

        // ---- parachutes ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A canopy fully open in its own frame (origin at the riser's end on the capsule, +Y up the axis): a riser to the confluence,
        /// suspension lines to the skirt, and the dome — gores bulging between their radial tapes, from a slightly in-turned skirt to a
        /// vent. Inflated diameter 0.68 D0 (a ringsail's projected/nominal ratio; the drogue's conical ribbon 0.6), dome height 0.42 of
        /// it. Every pass's vertex stage shapes it from inflation, reef, breathing and tears (CanopyShape.hlsl).
        /// </summary>
        /// <summary>The parachute set prefab (T5's ParachutesPresenter poses it per set): three drogue and three main canopies, hidden.</summary>
        static void BuildParachuteSet()
        {
            var root = new GameObject("Parachute");
            try
            {
                var set = root.AddComponent<Spatium.Gameplay.Vehicles.ParachuteCanopyView>();
                var drogues = new CanopyView[3];
                var mains = new CanopyView[3];
                for (int i = 0; i < 3; i++)
                {
                    drogues[i] = BuildCanopy(root.transform, "CanopyDrogue", nominalDiameter: 4f, riser: 12f, lines: 6f, gores: 24, rings: 14, drogue: true);
                    mains[i] = BuildCanopy(root.transform, "CanopyMain", nominalDiameter: 21.3f, riser: 8f, lines: 26f, gores: 48, rings: 22, drogue: false);
                }

                set.EditorAuthor(drogues, mains, 8f);
                SavePrefab(root, "Parachute", ParachuteAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static CanopyView BuildCanopy(Transform parent, string name, float nominalDiameter, float riser, float lines, int gores, int rings, bool drogue)
        {
            float projected = nominalDiameter * (drogue ? 0.6f : 0.68f);
            float radius = 0.5f * projected;
            float height = projected * (drogue ? 0.55f : 0.42f);
            float skirtY = riser + Mathf.Sqrt(Mathf.Max(1f, lines * lines - radius * radius));
            float apexY = skirtY + height;
            Mesh mesh = SaveMesh(CanopyMesh(riser, skirtY, radius, height, gores, rings), name);
            Material material = CanopyMaterial(name, gores, skirtY, apexY, drogue);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<CanopyView>();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
            renderer.enabled = false;

            // The cords: a line to every gore seam (anti-aliased by their shader, so all of them), and the riser.
            const float skirtAngle = -0.18f;
            Mesh cordMesh = SaveMesh(CordMesh(riser, skirtY, radius * Mathf.Cos(skirtAngle), apexY, gores, 0.045f, 0.07f), name + "Cords");
            var cords = new GameObject("Cords");
            cords.transform.SetParent(go.transform, false);
            cords.AddComponent<MeshFilter>().sharedMesh = cordMesh;
            var cordRenderer = cords.AddComponent<MeshRenderer>();
            cordRenderer.sharedMaterial = CordMaterial(name + "Cords", gores, riser, skirtY, apexY, drogue);
            cordRenderer.shadowCastingMode = ShadowCastingMode.Off;
            cordRenderer.receiveShadows = false;
            cordRenderer.enabled = false;
            view.EditorAuthor(renderer, cordRenderer, nominalDiameter);
            return view;
        }

        /// <summary>
        /// The cords as quads on their centre lines (uv: side −1 … 1, true width m), from the confluence to each seam's point on the skirt
        /// (just below it: the shader moves them as the skirt moves) and the riser from the capsule to the confluence. Each line starts a
        /// hair off the confluence so its direction is known there.
        /// </summary>
        static Mesh CordMesh(float riser, float skirtY, float skirtRadius, float apexY, int gores, float lineWidth, float riserWidth)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var confluence = new Vector3(0f, riser, 0f);
            void Cord(Vector3 a, Vector3 b, float width)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(b);
                uvs.Add(new Vector2(-1f, width));
                uvs.Add(new Vector2(1f, width));
                uvs.Add(new Vector2(-1f, width));
                uvs.Add(new Vector2(1f, width));
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 1);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }

            Cord(Vector3.zero, confluence, riserWidth);
            for (int g = 0; g < gores; g++)
            {
                float a = g / (float)gores * 2f * Mathf.PI;
                var skirt = new Vector3(skirtRadius * Mathf.Cos(a), skirtY - 0.03f, skirtRadius * Mathf.Sin(a));
                Cord(Vector3.Lerp(confluence, skirt, 0.003f), skirt, lineWidth);
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // The streamer stretches the lines' skirt end little; the bounds hold the canopy's whole height and width.
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f * apexY, 0f), new Vector3(2.4f * skirtRadius, apexY + 4f, 2.4f * skirtRadius));
            return mesh;
        }

        static Material CordMaterial(string name, int gores, float riser, float skirtY, float apexY, bool drogue)
        {
            Material material = LoadOrCreateMaterial($"{Folder}/{name}.mat", "Spatium/FX/Cord");
            material.SetVector("_CordColor", new Vector4(0.45f, 0.44f, 0.41f, 1f));
            material.SetFloat("_CordConfluenceY", riser);
            material.SetFloat("_CordPixelFloor", 1.1f);
            material.SetFloat("_CanopyGores", gores);
            material.SetFloat("_CanopySkirtY", skirtY);
            material.SetFloat("_CanopyApexY", apexY);
            // The cloth's breathing: the canopy's own (Breath, BreathRate).
            material.SetFloat("_CanopyBreath", Breath(drogue));
            material.SetFloat("_CanopyBreathRate", BreathRate(drogue));
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh CanopyMesh(float riser, float skirtY, float radius, float height, int gores, int rings)
        {
            const int perGore = 4;
            int around = gores * perGore;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            // The dome: φ from a little below the equator (the in-turned skirt) to the vent's edge.
            const float skirtAngle = -0.18f, ventAngle = 1.45f;
            for (int j = 0; j <= rings; j++)
            {
                float t = j / (float)rings;
                float phi = Mathf.Lerp(skirtAngle, ventAngle, t);
                float r = radius * Mathf.Cos(phi) / Mathf.Cos(0f);
                float y = skirtY + height * (Mathf.Sin(phi) - Mathf.Sin(skirtAngle)) / (1f - Mathf.Sin(skirtAngle));
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * 2f * Mathf.PI;
                    // Each gore bulges between its tapes.
                    float inGore = (i % perGore) / (float)perGore;
                    float bulge = 1f + 0.05f * Mathf.Sin(Mathf.PI * inGore) * (1f - t * 0.6f);
                    vertices.Add(new Vector3(r * bulge * Mathf.Cos(a), y, r * bulge * Mathf.Sin(a)));
                }
            }

            for (int j = 0; j < rings; j++)
            {
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + around + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }

            // The suspension lines and the riser are the cords' own mesh (CordMesh, Spatium/FX/Cord).
            var mesh = new Mesh { indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            // A streamer is up to 1.7× as long above the skirt as the dome (CanopyShape.hlsl): the bounds hold it.
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f * (skirtY + 2f * height), 0f), new Vector3(2.4f * radius, skirtY + 2f * height + 2f, 2.4f * radius));
            return mesh;
        }

        static Material CanopyMaterial(string name, int gores, float skirtY, float apexY, bool drogue)
        {
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find("HDRP/Lit");
            material.SetFloat("_DoubleSidedEnable", 1f);
            material.SetFloat("_DoubleSidedNormalMode", 0f);
            material.SetColor("_BaseColor", Color.white);
            HDMaterial.ValidateMaterial(material);
            int queue = material.renderQueue;
            material.shader = Shader.Find("Spatium/FX/Canopy");
            material.renderQueue = queue;
            material.SetFloat("_CanopyGores", gores);
            material.SetFloat("_CanopySkirtY", skirtY);
            material.SetFloat("_CanopyApexY", apexY);
            // The drogue: conical ribbon, finer bands, more white; the main: orange and white gores.
            material.SetColor("_CanopyColorA", drogue ? new Color(0.78f, 0.22f, 0.05f) : new Color(0.82f, 0.26f, 0.05f));
            material.SetColor("_CanopyColorB", new Color(0.86f, 0.85f, 0.81f));
            material.SetFloat("_CanopyTransmission", drogue ? 0.15f : 0.22f);
            material.SetFloat("_CanopyBreath", Breath(drogue));
            material.SetFloat("_CanopyBreathRate", BreathRate(drogue));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The skirt's breathing: its amplitude (share of the radius) and rate (Hz) — the cloth's and its cords' (one home).</summary>
        static float Breath(bool drogue) => drogue ? 0.05f : 0.035f;

        static float BreathRate(bool drogue) => drogue ? 0.9f : 0.35f;

        // ---- helpers ------------------------------------------------------------------------------------------------------------

        static MeshRenderer MeshChild(Transform parent, string name, Mesh mesh, Material material, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{Folder}/{name}.asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.normals = mesh.normals;
            existing.tangents = mesh.tangents;
            existing.uv = mesh.uv;
            existing.SetTriangles(mesh.triangles, 0);
            existing.bounds = mesh.bounds;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        static Material LoadOrCreateMaterial(string path, string shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader == null || material.shader.name != shader)
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }

                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        static void SavePrefab(GameObject root, string name, string address)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/{name}.prefab");
            ArtImportBuilder.MakeAddressable(prefab, address);
        }
    }
}
