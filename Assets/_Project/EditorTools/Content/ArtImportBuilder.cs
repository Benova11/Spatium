using System;
using System.Collections.Generic;
using System.IO;
using Spatium.Gameplay.Sites;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Stage 4 of the art pipeline: turns each gate-passed part folder (<c>Art/Parts/&lt;id&gt;/</c>: FBX, baked
    /// textures and the <c>.part.json</c> sidecar written by <c>tools/blender</c>) into HDRP materials, an
    /// addressable prefab with its exhaust plumes wired, and updates the part asset's measured size and nodes (each node's
    /// diameter as the sidecar states it; the bounding diameter where it states none). Facilities become addressable prefabs,
    /// grouped into pad sets by their id's prefix (<c>pad_*</c>, <c>pad9_*</c>): one <see cref="LaunchFacilityAsset"/> per set
    /// with its mount's vehicle-plane height and diameter, all listed in the <see cref="LaunchFacilityLibraryAsset"/>; the
    /// exhaust trail becomes an addressable prefab named in the <see cref="VehicleEffectsAsset"/>.
    /// Regenerates everything on each run: prefabs and materials are generated artefacts.
    /// </summary>
    public static class ArtImportBuilder
    {
        const string PartsRoot = "Assets/_Project/Art/Parts";
        const string FacilitiesRoot = "Assets/_Project/Art/Facilities";
        const string PrefabRoot = "Assets/_Project/Prefabs";
        const string FxRoot = "Assets/_Project/Art/FX";
        const string Data = "Assets/_Project/ScriptableObjects/";

        /// <summary>Every pad set's facility asset, written from the facilities' sidecars (one per set).</summary>
        public const string LaunchFacilitiesPath = Data + "Sites/LaunchFacilities.asset";

        /// <summary>Where a pad set's facility asset is written.</summary>
        static string FacilityPath(string set) => $"{Data}Sites/LaunchFacility_{set}.asset";

        /// <summary>The shared vehicle effects' addresses.</summary>
        public const string VehicleEffectsPath = Data + "Vehicles/VehicleEffects.asset";

        /// <summary>The exhaust smoke prefab's address.</summary>
        const string ExhaustTrailAddress = "FX/ExhaustTrail";
        const string SurfaceDustAddress = "FX/SurfaceDust";

        /// <summary>The mount's sidecar node that marks where the vehicle's stack bottom rests.</summary>
        const string VehicleNode = "node_vehicle";

        [Serializable]
        sealed class Sidecar
        {
            public string id;
            public string category;
            public BoundingCylinder bounding_cylinder;
            public Textures textures;
            public List<Marker> nodes;
            public List<Marker> markers;
            public List<Slot> material_slots;
        }

        [Serializable]
        sealed class BoundingCylinder
        {
            public float radius;
            public float length;
            public float z_min;
            public float z_max;
        }

        [Serializable]
        sealed class Textures
        {
            public string BaseColor;
            public string Normal;
            public string MaskMap;
            public string Emissive;
        }

        [Serializable]
        sealed class Marker
        {
            public string name;
            public float[] position;
            public float[] direction;
            public float diameter;
        }

        [Serializable]
        sealed class Slot
        {
            public int index;
            public string name;
        }

        [MenuItem("Spatium/Content/Import art")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var library = AssetDatabase.LoadAssetAtPath<PartLibraryAsset>(VehicleContentBuilder.PartLibraryPath);
            int count = 0;
            count += ImportFolder(PartsRoot, "Parts", library);
            count += ImportFolder(FacilitiesRoot, "Facilities", null);
            WriteLaunchFacilities();
            BuildExhaustTrail();
            BuildSurfaceDust();
            RecoveryFxBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ArtImportBuilder] Imported {count} art asset(s).");
        }

        /// <summary>The prefab path the importer writes for an asset id in a group ("Parts" or "Facilities").</summary>
        public static string PrefabPath(string group, string id) => $"{PrefabRoot}/{group}/{id}.prefab";

        static int ImportFolder(string root, string group, PartLibraryAsset library)
        {
            if (!AssetDatabase.IsValidFolder(root))
            {
                return 0;
            }

            int count = 0;
            foreach (string folder in AssetDatabase.GetSubFolders(root))
            {
                string id = Path.GetFileName(folder);
                string sidecarPath = $"{folder}/{id}.part.json";
                if (!File.Exists(sidecarPath) || !File.Exists($"{folder}/{id}.fbx"))
                {
                    continue;
                }

                Sidecar sidecar = JsonUtility.FromJson<Sidecar>(File.ReadAllText(sidecarPath));
                GameObject prefab = BuildPrefab(folder, group, sidecar, library);
                MakeAddressable(prefab, $"{group}/{id}");
                if (library != null)
                {
                    UpdatePartAsset(library, sidecar, $"{group}/{id}");
                }

                count++;
            }

            return count;
        }

        /// <summary>
        /// One launch facility asset per pad set — the facility pieces whose ids share the prefix before the first '_' (the
        /// 3.7 m set <c>pad_*</c>, the 9 m set <c>pad9_*</c>; a set's pieces share its pad frame) — with the height and
        /// diameter of the set's mount <c>node_vehicle</c> (the one home of those numbers at runtime), and the library that
        /// lists them. A set without a mount node is not offered.
        /// </summary>
        static void WriteLaunchFacilities()
        {
            if (!AssetDatabase.IsValidFolder(FacilitiesRoot))
            {
                return;
            }

            var addresses = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            var planes = new Dictionary<string, Marker>(StringComparer.Ordinal);
            foreach (string folder in AssetDatabase.GetSubFolders(FacilitiesRoot))
            {
                string id = Path.GetFileName(folder);
                string sidecarPath = $"{folder}/{id}.part.json";
                int split = id.IndexOf('_');
                if (!File.Exists(sidecarPath) || !File.Exists($"{folder}/{id}.fbx") || split <= 0)
                {
                    continue;
                }

                string set = id.Substring(0, split);
                if (!addresses.TryGetValue(set, out List<string> pieces))
                {
                    pieces = new List<string>();
                    addresses.Add(set, pieces);
                }

                pieces.Add($"Facilities/{id}");
                Sidecar sidecar = JsonUtility.FromJson<Sidecar>(File.ReadAllText(sidecarPath));
                foreach (Marker node in sidecar.nodes ?? new List<Marker>())
                {
                    if (node.name == VehicleNode)
                    {
                        planes[set] = node;
                    }
                }
            }

            var facilities = new List<LaunchFacilityAsset>();
            foreach (KeyValuePair<string, List<string>> set in addresses)
            {
                if (!planes.TryGetValue(set.Key, out Marker node))
                {
                    Debug.LogWarning($"[ArtImportBuilder] Pad set '{set.Key}' has no '{VehicleNode}' on a mount: it is not offered as a launch facility.");
                    continue;
                }

                set.Value.Sort(StringComparer.Ordinal);
                var asset = ContentUtil.LoadOrCreate<LaunchFacilityAsset>(FacilityPath(set.Key), out _);
                // Blender part space z is the pad frame's up; the sidecar stores floats.
                asset.EditorAuthor(set.Key, set.Value, System.Math.Round(node.position[2], 4), System.Math.Round(node.diameter, 4));
                EditorUtility.SetDirty(asset);
                facilities.Add(asset);
            }

            var library = ContentUtil.LoadOrCreate<LaunchFacilityLibraryAsset>(LaunchFacilitiesPath, out _);
            library.EditorAuthor(facilities);
            EditorUtility.SetDirty(library);
        }

        static GameObject BuildPrefab(string folder, string group, Sidecar sidecar, PartLibraryAsset library)
        {
            string id = sidecar.id;
            ConfigureModel($"{folder}/{id}.fbx");
            Material[] materials = BuildMaterials(folder, sidecar);

            var root = new GameObject(id);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{id}.fbx"));
                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                // The FBX arrives as Blender (x, y, z) -> Unity (-x, z, -y); the simulation's part frame maps
                // (x, y, z) -> (x, z, y). Half a turn about the stack axis makes the two agree.
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] shared = renderer.sharedMaterials;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        shared[i] = MaterialFor(shared[i], sidecar, materials);
                    }

                    renderer.sharedMaterials = shared;
                }

                var plumes = new List<UnityEngine.Object>();
                if (sidecar.markers != null)
                {
                    foreach (Marker marker in sidecar.markers)
                    {
                        if (marker.name.StartsWith("fx_thrust", StringComparison.Ordinal))
                        {
                            plumes.Add(BuildPlume(root.transform, sidecar, marker, library));
                        }
                    }
                }

                // Appendages authored deployed (wings, antenna, legs) are saved stowed, with their deployed pose on the view.
                PartMechanismImport.Apply(root, model.transform, File.ReadAllText($"{folder}/{id}.part.json"));

                var visual = root.AddComponent<PartVisual>();
                ContentUtil.WriteList(visual, "_plumes", plumes.ToArray());

                string path = PrefabPath(group, id);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static void ConfigureModel(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            // The FBX carries metres (Blender exports at unit scale): without the file's scale a fresh importer reads them as centimetres
            // and the model arrives 100 times too big.
            bool changed = !importer.useFileScale || importer.globalScale != 1f
                || importer.bakeAxisConversion || importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard
                || importer.importTangents != ModelImporterTangents.CalculateMikk || importer.importNormals != ModelImporterNormals.Import
                || importer.importCameras || importer.importLights || importer.animationType != ModelImporterAnimationType.None;
            if (changed)
            {
                importer.useFileScale = true;
                importer.globalScale = 1f;
                importer.bakeAxisConversion = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.importCameras = false;
                importer.importLights = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.SaveAndReimport();
            }
        }

        static Material[] BuildMaterials(string folder, Sidecar sidecar)
        {
            Texture baseColour = ImportPartTexture($"{folder}/{sidecar.textures.BaseColor}", TextureImporterType.Default, true);
            Texture normal = ImportPartTexture($"{folder}/{sidecar.textures.Normal}", TextureImporterType.NormalMap, false);
            Texture mask = ImportPartTexture($"{folder}/{sidecar.textures.MaskMap}", TextureImporterType.Default, false);
            Texture emissive = string.IsNullOrEmpty(sidecar.textures.Emissive)
                ? null
                : ImportPartTexture($"{folder}/{sidecar.textures.Emissive}", TextureImporterType.Default, true);

            var materials = new Material[sidecar.material_slots.Count];
            for (int i = 0; i < materials.Length; i++)
            {
                string path = $"{folder}/{sidecar.material_slots[i].name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("HDRP/Lit"));
                    AssetDatabase.CreateAsset(material, path);
                }

                material.SetTexture("_BaseColorMap", baseColour);
                material.SetColor("_BaseColor", Color.white);
                material.SetTexture("_NormalMap", normal);
                material.SetFloat("_NormalScale", 1f);
                material.SetTexture("_MaskMap", mask);
                material.SetFloat("_Metallic", 1f);
                material.SetFloat("_Smoothness", 1f);
                material.SetFloat("_SmoothnessRemapMin", 0f);
                material.SetFloat("_SmoothnessRemapMax", 1f);
                material.SetFloat("_AORemapMin", 0f);
                material.SetFloat("_AORemapMax", 1f);
                if (emissive != null)
                {
                    // The glow's strength is driven from code (hot nozzles); the map only says where.
                    material.SetTexture("_EmissiveColorMap", emissive);
                    material.SetColor("_EmissiveColor", Color.black);
                }

                HDMaterial.ValidateMaterial(material);
                EditorUtility.SetDirty(material);
                materials[i] = material;
            }

            return materials;
        }

        static Material MaterialFor(Material imported, Sidecar sidecar, Material[] materials)
        {
            if (imported != null)
            {
                for (int i = 0; i < sidecar.material_slots.Count; i++)
                {
                    if (imported.name == sidecar.material_slots[i].name)
                    {
                        return materials[i];
                    }
                }
            }

            return materials[0];
        }

        internal static Texture ImportPartTexture(string path, TextureImporterType type, bool srgb)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path)
                ?? throw new InvalidOperationException($"Texture not found: {path}");
            if (importer.textureType != type || importer.sRGBTexture != srgb || importer.anisoLevel != 8 || importer.maxTextureSize != 4096)
            {
                importer.textureType = type;
                importer.sRGBTexture = srgb;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 4096;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }

        static UnityEngine.Object BuildPlume(Transform root, Sidecar sidecar, Marker marker, PartLibraryAsset library)
        {
            // Sea-level engines (boosters) burn narrow, long and bright; a vacuum engine's plume is wide and faint. Which is
            // which is the part data's one rule (EngineModuleData.IsSeaLevelEngine), the same the flight sound uses.
            bool vacuum = !IsSeaLevelEngine(library, sidecar.id);
            float exitRadius = sidecar.bounding_cylinder.radius * (vacuum ? 0.95f : 0.7f);
            float length = exitRadius * (vacuum ? 10f : 75f);
            // Ambient pressure (EnginePlumeView.SetOutput): a booster's plume widens from narrow and long at sea level to a broad,
            // fainter, shorter plume by staging altitude; a vacuum engine's is tuned for vacuum and only narrows in thick air.
            float seaLevelExpansion = vacuum ? 0.5f : 0.25f, vacuumExpansion = vacuum ? 1.6f : 5f;
            EngineModuleData data = EngineData(library, sidecar.id);
            if (data != null && data.plumeVacuumExpansion > 0)
            {
                vacuumExpansion = (float)data.plumeVacuumExpansion;
            }

            float vacuumIntensity = vacuum ? 1f : 0.5f;
            if (data != null && data.plumeVacuumIntensity > 0)
            {
                vacuumIntensity = (float)data.plumeVacuumIntensity;
            }

            float vacuumLength = vacuum ? 1f : 0.85f;

            var plume = new GameObject("Plume " + marker.name);
            plume.transform.SetParent(root, false);
            // Sidecar positions are Blender part space = the simulation's part frame: (x, y, z) -> scene (x, z, y).
            plume.transform.localPosition = new Vector3(marker.position[0], marker.position[2], marker.position[1]);
            plume.AddComponent<MeshFilter>().sharedMesh = PlumeMesh(exitRadius, length, vacuum ? 2.2f : 1.9f,
                Mathf.Max(1f, vacuumLength), Mathf.Max(seaLevelExpansion, vacuumExpansion));
            var renderer = plume.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = PlumeMaterial(vacuum);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false;

            var view = plume.AddComponent<EnginePlumeView>();
            ContentUtil.Write(view, ("_renderer", renderer), ("_fullIntensity", vacuum ? 12000f : 220000f), ("_fullLightIntensity", 0f),
                ("_seaLevelExpansion", seaLevelExpansion), ("_vacuumExpansion", vacuumExpansion),
                ("_vacuumIntensity", vacuumIntensity), ("_vacuumLength", vacuumLength));
            return view;
        }

        /// <summary>The part's engine data, or null.</summary>
        static EngineModuleData EngineData(PartLibraryAsset library, string partId)
        {
            for (int i = 0; library != null && i < library.Parts.Count; i++)
            {
                if (library.Parts[i].Id != partId)
                {
                    continue;
                }

                for (int m = 0; m < library.Parts[i].Modules.Count; m++)
                {
                    if (library.Parts[i].Modules[m] is EngineModuleData engine)
                    {
                        return engine;
                    }
                }
            }

            return null;
        }

        /// <summary>Does the part asset for <paramref name="partId"/> carry a sea-level engine? A part without data counts as sea-level.</summary>
        static bool IsSeaLevelEngine(PartLibraryAsset library, string partId)
        {
            if (library != null)
            {
                for (int i = 0; i < library.Parts.Count; i++)
                {
                    PartAsset part = library.Parts[i];
                    if (part.Id != partId)
                    {
                        continue;
                    }

                    for (int m = 0; m < part.Modules.Count; m++)
                    {
                        if (part.Modules[m] is EngineModuleData engine)
                        {
                            return engine.IsSeaLevelEngine;
                        }
                    }
                }
            }

            Debug.LogWarning($"[ArtImportBuilder] '{partId}' has thrust markers but no engine data in the part library; its plume is tuned for sea level.");
            return true;
        }

        static Material PlumeMaterial(bool vacuum)
        {
            string path = $"{FxRoot}/Plume{(vacuum ? "Vacuum" : "SeaLevel")}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(FxRoot);
                material = new Material(Shader.Find("Spatium/FX/Plume"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_CoreColor", vacuum ? new Color(0.72f, 0.82f, 1f) : new Color(1f, 0.88f, 0.66f));
            material.SetColor("_EdgeColor", vacuum ? new Color(0.35f, 0.5f, 1f) : new Color(1f, 0.45f, 0.14f));
            material.SetFloat("_Expansion", vacuum ? 1.6f : 0.25f);
            material.SetFloat("_Diamonds", vacuum ? 0f : 0.55f);
            material.SetFloat("_Softness", vacuum ? 1.4f : 2.2f);
            // In vacuum a methalox flame has no air to finish burning in: a faint blue-violet cone (Plume.shader's _Vacuum).
            material.SetColor("_VacuumCoreColor", new Color(0.78f, 0.8f, 1f));
            material.SetColor("_VacuumEdgeColor", new Color(0.5f, 0.42f, 1f));
            material.SetFloat("_VacuumFalloff", 4.5f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// An open cone along −Y from the nozzle exit: uv.y runs 0 (exit) to 1 (tip). Its bounds hold the shape at its largest
        /// (<see cref="PlumeBounds"/>), so the renderer is never culled while the plume shader stretches and widens it.
        /// </summary>
        static Mesh PlumeMesh(float exitRadius, float length, float flare, float maxLengthScale, float maxExpansion)
        {
            string path = $"{FxRoot}/Plume_r{Mathf.RoundToInt(exitRadius * 100f)}_l{Mathf.RoundToInt(length * 10f)}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.bounds = PlumeBounds(exitRadius, length, flare, maxLengthScale, maxExpansion);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            const int segments = 28;
            const int rings = PlumeRings;
            var vertices = new Vector3[(segments + 1) * (rings + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * rings * 6];
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float radius = PlumeRadius(exitRadius, flare, v);
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s / (float)segments * Mathf.PI * 2f;
                    var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    int index = r * (segments + 1) + s;
                    vertices[index] = radial * radius + Vector3.down * (v * length);
                    normals[index] = radial;
                    uvs[index] = new Vector2(s / (float)segments, v);
                }
            }

            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s;
                    int b = a + segments + 1;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            }

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path), vertices = vertices, normals = normals, uv = uvs, triangles = triangles };
            mesh.bounds = PlumeBounds(exitRadius, length, flare, maxLengthScale, maxExpansion);
            Directory.CreateDirectory(FxRoot);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Rings along the plume cone (uv.y steps).</summary>
        const int PlumeRings = 14;

        /// <summary>The cone's radius at <paramref name="v"/> (0 exit, 1 tip): widens a little past the exit, then tapers to a point.</summary>
        static float PlumeRadius(float exitRadius, float flare, float v) =>
            exitRadius * Mathf.Lerp(1f, flare, Mathf.Sin(v * Mathf.PI * 0.5f)) * (1f - v * v * 0.85f);

        /// <summary>
        /// The plume's largest extent once Plume.shader's vertex stage has moved it: along −Y, length × level (≤ 1) × flicker
        /// (≤ 1.04) × <paramref name="maxLengthScale"/>; across, each ring's radius × (1 + expansion × v × (1.5 − 0.5 level)),
        /// largest at level 0 and <paramref name="maxExpansion"/> (the view's widest setting). Keep in step with the shader.
        /// </summary>
        static Bounds PlumeBounds(float exitRadius, float length, float flare, float maxLengthScale, float maxExpansion)
        {
            // The shader moves vertices only; between rings the surface is linear, so the rings bound it.
            float across = 0f;
            for (int r = 0; r <= PlumeRings; r++)
            {
                float v = r / (float)PlumeRings;
                across = Mathf.Max(across, PlumeRadius(exitRadius, flare, v) * (1f + maxExpansion * v * 1.5f));
            }

            float along = length * 1.04f * maxLengthScale;
            return new Bounds(new Vector3(0f, -0.5f * along, 0f), new Vector3(2f * across, along, 2f * across));
        }

        const string ExhaustTrailPath = PrefabRoot + "/FX/ExhaustTrail.prefab";

        /// <summary>The smoke a firing vehicle leaves in air: a world-space particle prefab shared by every vehicle.</summary>
        static void BuildExhaustTrail()
        {
            const string texturePath = FxRoot + "/puff.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            const string materialPath = FxRoot + "/ExhaustSmoke.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Unlit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.SetFloat("_SurfaceType", 1f);
            // Additive: a thin sheet of grains adds the sunlight it scatters (it hides little of the ground behind it); its colour
            // is that contribution, nits (HDRP's unlit shader takes the particle colour's RGB, not its alpha).
            material.SetFloat("_BlendMode", 1f);
            material.SetFloat("_ZWrite", 0f);
            // The sheets lie flat on the ground: seen from above or (rarely) below.
            material.SetFloat("_DoubleSidedEnable", 1f);
            material.SetTexture("_UnlitColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            // Sunlit smoke: unlit, so its brightness is authored for daylight exposure (nits).
            material.SetColor("_UnlitColor", new Color(1f, 1f, 1f, 1f));
            material.SetColor("_EmissiveColor", Color.black);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);

            var root = new GameObject("ExhaustTrail");
            try
            {
                var particles = root.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 1200;
                main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 22f);
                main.startSize = new ParticleSystem.MinMaxCurve(7f, 12f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = -0.012f;
                main.startColor = new Color(12000f, 11600f, 11000f, 0.55f);

                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 0f;

                ParticleSystem.ShapeModule shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 2.2f;

                ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.25f, 1.6f), new Keyframe(1f, 4.2f)));

                ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = 0.08f;
                drag.limit = 3f;

                ParticleSystem.ColorOverLifetimeModule colour = particles.colorOverLifetime;
                colour.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.82f, 0.6f), 0f), new GradientColorKey(Color.white, 0.08f), new GradientColorKey(new Color(0.85f, 0.85f, 0.87f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
                colour.color = gradient;

                ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.sortMode = ParticleSystemSortMode.Distance;

                var view = root.AddComponent<ExhaustTrailView>();
                ContentUtil.Write(view, ("_particles", particles), ("_fullRate", 55f));

                Directory.CreateDirectory(Path.GetDirectoryName(ExhaustTrailPath)!);
                MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, ExhaustTrailPath), ExhaustTrailAddress);
                var effects = ContentUtil.LoadOrCreate<VehicleEffectsAsset>(VehicleEffectsPath, out _);
                effects.EditorAuthor(ExhaustTrailAddress);
                EditorUtility.SetDirty(effects);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        const string SurfaceDustPath = PrefabRoot + "/FX/SurfaceDust.prefab";

        /// <summary>
        /// Regolith blown off airless ground by a firing engine (Sprint 4 T7): thin sheets of grains thrown radially outward a few
        /// degrees above the ground, ballistic under lunar gravity (0.165 g), no drag, a second of flight — drawn as streaks
        /// stretched along their velocity. Unlit: its brightness is authored for sunlit regolith at daylight exposure (nits).
        /// </summary>
        static void BuildSurfaceDust()
        {
            const string texturePath = FxRoot + "/puff.png";
            const string materialPath = FxRoot + "/SurfaceDust.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null || material.shader.name != "Spatium/FX/Dust")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(materialPath);
                }

                material = new Material(Shader.Find("Spatium/FX/Dust"));
                AssetDatabase.CreateAsset(material, materialPath);
            }

            // Additive and pre-exposed (Dust.shader): a thin sheet adds the sunlight it scatters and hides little behind it.
            // A sheet at its centre adds ~2500 nits (the sunlit regolith is ~4000); its soft puff and its fade over its life thin it.
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetFloat("_Radiance", 2500f);
            material.SetFloat("_ForwardScatter", 1.5f);
            material.SetFloat("_ForwardScatterPower", 4f);
            EditorUtility.SetDirty(material);

            var root = new GameObject("SurfaceDust");
            try
            {
                var particles = root.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 8000;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(25f, 70f);
                // Soft sheets lying on the ground (flat quads in the emitter's frame, whose up is the ground's), overlapping into a
                // continuous film that thins as it spreads.
                main.startSize = new ParticleSystem.MinMaxCurve(3f, 7f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(90f * Mathf.Deg2Rad);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f);
                // Gravity is the body's, along the ground's down, set by the view (a force in the emitter's frame).
                main.gravityModifier = 0f;
                // The sheet's tint and full-sunlight weight (its radiance is the material's).
                main.startColor = new Color(1f, 0.97f, 0.93f, 1f);

                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 0f;

                // A ring on the ground 3–10 m from the nozzle axis, where the jet turns along the surface (the shape's circle
                // turned into the X–Z plane, emitting from its outer 70 %): grains leave it radially.
                ParticleSystem.ShapeModule shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 10f;
                shape.radiusThickness = 0.7f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                // Born a little above the ground so the flat sheets do not sink into it as they start.
                shape.position = new Vector3(0f, 0.4f, 0f);

                ParticleSystem.ForceOverLifetimeModule fall = particles.forceOverLifetime;
                fall.enabled = true;
                fall.space = ParticleSystemSimulationSpace.Local;
                fall.x = new ParticleSystem.MinMaxCurve(0f);
                fall.y = new ParticleSystem.MinMaxCurve(-1.62f);
                fall.z = new ParticleSystem.MinMaxCurve(0f);

                // The jet's own unsteadiness along the surface (no air: it is the gas sheet, not wind): a light, slow wobble.
                ParticleSystem.NoiseModule wobble = particles.noise;
                wobble.enabled = true;
                wobble.strength = 3f;
                wobble.frequency = 0.3f;
                wobble.scrollSpeed = 0.5f;
                wobble.damping = true;

                // A few degrees up off the ground (a few m/s against tens to a hundred along it).
                ParticleSystem.VelocityOverLifetimeModule lift = particles.velocityOverLifetime;
                lift.enabled = true;
                lift.space = ParticleSystemSimulationSpace.Local;
                lift.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                lift.y = new ParticleSystem.MinMaxCurve(1f, 2.5f);

                // Spreading as it flies: a sheet a few metres across at the ring, twice that where it fades.
                ParticleSystem.SizeOverLifetimeModule spread = particles.sizeOverLifetime;
                spread.enabled = true;
                spread.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                lift.z = new ParticleSystem.MinMaxCurve(0f, 0f);

                ParticleSystem.ColorOverLifetimeModule colour = particles.colorOverLifetime;
                colour.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    // Additive: the fade is in the colour (black adds nothing) — in quickly, thinning as the sheet spreads.
                    new[] { new GradientColorKey(Color.black, 0f), new GradientColorKey(Color.white, 0.1f), new GradientColorKey(new Color(0.45f, 0.45f, 0.45f), 0.55f),
                        new GradientColorKey(Color.black, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                colour.color = gradient;

                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                // Billboards held in the emitter's frame (not facing the camera), each turned flat onto the ground by its 3D
                // start rotation: the particle colour reaches the unlit shader as it does for any billboard.
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.alignment = ParticleSystemRenderSpace.Local;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.sortMode = ParticleSystemSortMode.Distance;

                var view = root.AddComponent<SurfaceDustView>();
                ContentUtil.Write(view, ("_particles", particles), ("_fullRate", 6000f), ("_sunlit", main.startColor.color));

                Directory.CreateDirectory(Path.GetDirectoryName(SurfaceDustPath)!);
                MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, SurfaceDustPath), SurfaceDustAddress);
                var effects = ContentUtil.LoadOrCreate<VehicleEffectsAsset>(VehicleEffectsPath, out _);
                effects.EditorAuthorDust(SurfaceDustAddress);
                EditorUtility.SetDirty(effects);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        internal static void MakeAddressable(GameObject prefab, string address)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
            entry.address = address;
            EditorUtility.SetDirty(settings);
        }

        static void UpdatePartAsset(PartLibraryAsset library, Sidecar sidecar, string address)
        {
            for (int i = 0; i < library.Parts.Count; i++)
            {
                PartAsset part = library.Parts[i];
                if (part.Id == sidecar.id)
                {
                    BoundingCylinder cylinder = sidecar.bounding_cylinder;
                    double centre = 0.5 * (cylinder.z_min + cylinder.z_max);
                    var nodes = new List<AttachNodeData>();
                    foreach (Marker node in sidecar.nodes)
                    {
                        // "node_stack_top" -> "stack_top"; positions become relative to the cylinder's centre.
                        nodes.Add(new AttachNodeData
                        {
                            id = node.name.StartsWith("node_", StringComparison.Ordinal) ? node.name.Substring(5) : node.name,
                            x = node.position[0], y = node.position[1], z = node.position[2] - centre,
                            directionX = node.direction[0], directionY = node.direction[1], directionZ = node.direction[2],
                            size = node.diameter > 0 ? System.Math.Round(node.diameter, 4) : 2.0 * cylinder.radius,
                        });
                    }

                    part.EditorSetVisual(cylinder.radius, cylinder.length, centre, address, nodes);
                    EditorUtility.SetDirty(part);
                }
            }
        }
    }
}
