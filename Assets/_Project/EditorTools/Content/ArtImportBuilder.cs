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

        /// <summary>An apron's markers for the site's ground: its half size, and its flame trench's half width and depth (Sprint 6 T2).</summary>
        const string ApronMarker = "ground_apron", TrenchMarker = "ground_trench";

        /// <summary>The id prefix of the site's own pieces (site frame), shared by every pad set.</summary>
        const string SiteSet = "site";

        /// <summary>A facility's floodlight markers (light_flood_n, direction = the beam).</summary>
        const string FloodlightMarker = "light_flood_";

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
            public float[] size;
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
            // The site's ground patch, its deluge cloud, the floodlights' beam material and the launch look's settings (Sprint 6 T2).
            LaunchSiteContentBuilder.Build();
            WriteLaunchFacilities();
            BuildExhaustTrail();
            ExhaustColumnContent.Build();
            PartPlaceholderContent.Build();
            BuildSurfaceDust();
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
            var aprons = new Dictionary<string, Marker>(StringComparer.Ordinal);
            var trenches = new Dictionary<string, Marker>(StringComparer.Ordinal);
            // The ground patch is generated here (LaunchSiteContentBuilder), the rest of the site's pieces by tools/blender.
            var sitePieces = new List<string> { LaunchSiteContentBuilder.GroundAddress, LaunchSiteContentBuilder.LampsAddress, LaunchSiteContentBuilder.VegetationAddress };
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
                if (set == SiteSet)
                {
                    // The site's own pieces (site frame, every pad set shares them).
                    sitePieces.Add($"Facilities/{id}");
                    continue;
                }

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

                foreach (Marker marker in sidecar.markers ?? new List<Marker>())
                {
                    if (marker.name == ApronMarker && marker.size != null && marker.size.Length == 2)
                    {
                        aprons[set] = marker;
                    }
                    else if (marker.name == TrenchMarker && marker.size != null && marker.size.Length == 2)
                    {
                        trenches[set] = marker;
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
                if (aprons.TryGetValue(set.Key, out Marker apron) && trenches.TryGetValue(set.Key, out Marker trench))
                {
                    // ground_apron's size: the apron's half size (x, y); ground_trench's: the trench's half width and depth.
                    asset.EditorAuthorApron(apron.size[0], trench.size[0], trench.size[1]);
                }
                else
                {
                    Debug.LogWarning($"[ArtImportBuilder] Pad set '{set.Key}' has no {ApronMarker}/{TrenchMarker} markers on its apron: the site's ground keeps its defaults.");
                }

                EditorUtility.SetDirty(asset);
                facilities.Add(asset);
            }

            var library = ContentUtil.LoadOrCreate<LaunchFacilityLibraryAsset>(LaunchFacilitiesPath, out _);
            sitePieces.Sort(StringComparer.Ordinal);
            library.EditorAuthor(facilities, sitePieces);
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

                if (group == "Facilities")
                {
                    BuildFloodlights(root.transform, sidecar);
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
            // The visible plume: a sea-level engine's afterburning tail runs some 120 exit radii; a vacuum engine's glow a few diameters.
            float length = exitRadius * (vacuum ? 10f : 120f);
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

            // In thinning air a sea-level engine's jet under-expands: the tail stretches as it balloons (Plume.shader).
            float vacuumLength = vacuum ? 1f : 2.2f;

            var plume = new GameObject("Plume " + marker.name);
            plume.transform.SetParent(root, false);
            // Sidecar positions are Blender part space = the simulation's part frame: (x, y, z) -> scene (x, z, y).
            plume.transform.localPosition = new Vector3(marker.position[0], marker.position[2], marker.position[1]);
            plume.AddComponent<MeshFilter>().sharedMesh = PlumeMesh(exitRadius, length, Mathf.Max(1f, vacuumLength),
                Mathf.Max(seaLevelExpansion, vacuumExpansion), vacuum ? VacuumSpread : SeaLevelSpread);
            var renderer = plume.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = PlumeMaterial(vacuum);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false;

            var view = plume.AddComponent<EnginePlumeView>();
            ContentUtil.Write(view, ("_renderer", renderer), ("_fullIntensity", vacuum ? 12000f : SeaLevelPlumeLuminance), ("_fullLightIntensity", 0f),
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

            material.SetColor("_CoreColor", vacuum ? new Color(0.72f, 0.82f, 1f) : new Color(1f, 0.9f, 0.72f));
            material.SetColor("_EdgeColor", vacuum ? new Color(0.35f, 0.5f, 1f) : new Color(1f, 0.52f, 0.18f));
            material.SetColor("_TailColor", vacuum ? new Color(0.3f, 0.35f, 0.9f) : new Color(0.95f, 0.36f, 0.11f));
            material.SetFloat("_Expansion", vacuum ? 1.6f : 0.25f);
            material.SetFloat("_Diamonds", vacuum ? 0f : 0.7f);
            material.SetFloat("_DiamondSpacing", 1.15f);
            material.SetFloat("_CoreLength", vacuum ? 2f : 4.5f);
            material.SetFloat("_Spread", vacuum ? VacuumSpread : SeaLevelSpread);
            material.SetFloat("_TailDecay", vacuum ? 3.2f : 2.4f);
            material.SetFloat("_MaxExposed", 14f);
            // In vacuum a methalox flame has no air to finish burning in: a faint blue-violet cone (Plume.shader's _Vacuum).
            material.SetColor("_VacuumCoreColor", new Color(0.78f, 0.8f, 1f));
            material.SetColor("_VacuumEdgeColor", new Color(0.5f, 0.42f, 1f));
            material.SetFloat("_VacuumFalloff", 4.5f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The plume's mixing-layer spread, σ per metre downstream (Plume.shader's _Spread): one home for the material and the bounds.</summary>
        const float SeaLevelSpread = 0.085f, VacuumSpread = 0.14f;

        /// <summary>
        /// The plume's bounding cone's topology: rings along −Y from the nozzle exit (uv.y 0 at the exit, 1 at the tip), uv.x around, and
        /// uv2 = (exit radius, sea-level length) — Plume.shader's vertex stage builds the cone this frame's plume needs from them. Its bounds
        /// hold the largest such cone (<see cref="PlumeBounds"/>), so the renderer is never culled.
        /// </summary>
        static Mesh PlumeMesh(float exitRadius, float length, float maxLengthScale, float maxExpansion, float spread)
        {
            string path = $"{FxRoot}/Plume_r{Mathf.RoundToInt(exitRadius * 100f)}_l{Mathf.RoundToInt(length * 10f)}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created)
            {
                mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            }

            const int segments = 28;
            const int rings = PlumeRings;
            var vertices = new Vector3[(segments + 1) * (rings + 1)];
            var uvs = new Vector2[vertices.Length];
            var shape = new Vector2[vertices.Length];
            var triangles = new int[segments * rings * 6];
            for (int r = 0; r <= rings; r++)
            {
                // Rings crowd toward the exit, where the jet's width changes fastest.
                float v = Mathf.Pow(r / (float)rings, 1.6f);
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s / (float)segments * Mathf.PI * 2f;
                    int index = r * (segments + 1) + s;
                    vertices[index] = new Vector3(Mathf.Cos(angle) * exitRadius, -v * length, Mathf.Sin(angle) * exitRadius);
                    uvs[index] = new Vector2(s / (float)segments, v);
                    shape[index] = new Vector2(exitRadius, length);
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

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.uv2 = shape;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.bounds = PlumeBounds(exitRadius, length, maxLengthScale, maxExpansion, spread);
            if (created)
            {
                Directory.CreateDirectory(FxRoot);
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }

            return mesh;
        }

        /// <summary>Rings along the plume cone (uv.y steps).</summary>
        const int PlumeRings = 18;

        /// <summary>
        /// The plume's largest extent once Plume.shader's vertex stage has built it: along −Y, length × level (≤ 1) × the largest length
        /// scale × 1.08; across, 2.4 σ + 5 cm with σ = r(0.62 + expansion) + spread·a·1.6 (the widest: vacuum, at the tip). Keep in step
        /// with the shader's PlumeLength / PlumeSigma.
        /// </summary>
        static Bounds PlumeBounds(float exitRadius, float length, float maxLengthScale, float maxExpansion, float spread)
        {
            float along = length * maxLengthScale * 1.08f;
            float across = 3.2f * (exitRadius * (0.62f + maxExpansion) + spread * along * 1.6f) + 0.05f;
            return new Bounds(new Vector3(0f, -0.5f * along, 0f), new Vector3(2f * across, along, 2f * across));
        }

        const string ExhaustTrailPath = PrefabRoot + "/FX/ExhaustTrail.prefab";

        /// <summary>The lit smoke and steam material (Spatium/FX/Smoke) on the billow sheet (tools/art/gen_billow.py), shared by the trail and the pad's cloud.</summary>
        internal const string SmokeMaterialPath = FxRoot + "/ExhaustSmoke.mat";
        internal const string BillowTexturePath = FxRoot + "/billow.png";

        internal static Material SmokeMaterial(string path, float dense, float forward)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(BillowTexturePath)
                ?? throw new InvalidOperationException($"Texture not found: {BillowTexturePath} (tools/art/gen_billow.py)");
            if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp || importer.sRGBTexture)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                // Its channels are data (shading, thickness, coverage), not colour.
                importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader.name != "Spatium/FX/Smoke")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }

                material = new Material(Shader.Find("Spatium/FX/Smoke"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(BillowTexturePath));
            material.SetFloat("_Albedo", 0.88f);
            material.SetFloat("_Forward", forward);
            material.SetFloat("_Dense", dense);
            material.SetFloat("_Soft", 6f);
            material.SetFloat("_PlumeSoftening", 14f);
            material.SetFloat("_Thick", 1.6f);
            material.SetTexture("_Noise", LaunchCloudContent.BillowNoise());
            material.SetFloat("_NoiseScale", 40f);
            material.SetFloat("_Erosion", 0.6f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// The smoke a firing vehicle leaves in air: a world-space particle prefab shared by every vehicle — lit billows of the cooled
        /// exhaust (Spatium/FX/Smoke: sunlit by day, lit from within by the plume at night, dark beyond its light), formed an authored
        /// distance down the plume, and the plumes' light (a shadowed point light the plume-light presenter places and sets).
        /// </summary>
        static void BuildExhaustTrail()
        {
            Material material = SmokeMaterial(SmokeMaterialPath, 0.65f, 0.45f);

            var root = new GameObject("ExhaustTrail");
            try
            {
                var particles = root.AddComponent<ParticleSystem>();
                ParticleSystem.MainModule main = particles.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 4500;
                main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 26f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 16f);
                main.startSize = new ParticleSystem.MinMaxCurve(18f, 30f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = -0.01f;
                // rgb: the cooled exhaust's albedo tint (water vapour and soot: a warm white-grey), a: its opacity.
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.84f, 0.81f, 0.85f), new Color(0.78f, 0.76f, 0.74f, 0.7f));

                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 0f;

                ParticleSystem.ShapeModule shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 3.5f;

                ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(0.2f, 1.8f), new Keyframe(1f, 4.5f)));

                ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = 0.08f;
                drag.limit = 3f;

                ParticleSystem.ColorOverLifetimeModule colour = particles.colorOverLifetime;
                colour.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.04f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
                colour.color = gradient;

                ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

                // Four puff shapes in the sheet: each particle takes one.
                ParticleSystem.TextureSheetAnimationModule sheet = particles.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 2;
                sheet.numTilesY = 2;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.999f);
                sheet.cycleCount = 1;

                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.sortMode = ParticleSystemSortMode.Distance;

                // The plumes' light: a shadowed point light (candela), placed and set by PlumeLightPresenter.
                var glowObject = new GameObject("Plume Light");
                glowObject.transform.SetParent(root.transform, false);
                var glow = glowObject.AddComponent<Light>();
                glow.type = LightType.Point;
                var glowData = glowObject.AddComponent<HDAdditionalLightData>();
                HDAdditionalLightData.InitDefaultHDAdditionalLightData(glowData);
                glow.type = LightType.Point;
                glow.lightUnit = UnityEngine.Rendering.LightUnit.Candela;
                glow.intensity = 0f;
                // Far-reaching (S6 T9): the plume lights the site for kilometres; beyond the shadow distance it is an unshadowed fill.
                glow.range = 9000f;
                glow.color = new Color(1f, 0.62f, 0.32f);
                glowData.shapeRadius = 4f;
                glowData.EnableShadows(true);
                glowData.SetShadowResolution(512);
                glow.enabled = false;

                var view = root.AddComponent<ExhaustTrailView>();
                ContentUtil.Write(view, ("_particles", particles), ("_fullRate", 240f), ("_emissionOffset", 22f), ("_glow", glow));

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

        /// <summary>
        /// A facility's floodlights (Sprint 6 T2): an HDRP spot light (candela) at each <c>light_flood_&lt;n&gt;</c> marker along its
        /// direction, its shaft in the air (Spatium/FX/Beam on a cone), all held by a <see cref="FloodlightsView"/> on the root. The
        /// marker's size is (its luminous intensity, MCd; 1 to cast shadows). They start off; the pad's lights presenter turns them on.
        /// </summary>
        static void BuildFloodlights(Transform root, Sidecar sidecar)
        {
            var lights = new List<Light>();
            var intensities = new List<float>();
            var beams = new List<Renderer>();
            foreach (Marker marker in sidecar.markers ?? new List<Marker>())
            {
                if (!marker.name.StartsWith(FloodlightMarker, StringComparison.Ordinal))
                {
                    continue;
                }

                // Sidecar positions are Blender part space = the site frame: (x, y, z) -> scene (x, z, y).
                var direction = new Vector3(marker.direction[0], marker.direction[2], marker.direction[1]).normalized;
                var lamp = new GameObject(marker.name);
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = new Vector3(marker.position[0], marker.position[2], marker.position[1]);
                lamp.transform.localRotation = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) < 0.99f ? Vector3.up : Vector3.forward);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Spot;
                var data = lamp.AddComponent<HDAdditionalLightData>();
                HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
                light.type = LightType.Spot;
                light.lightUnit = UnityEngine.Rendering.LightUnit.Candela;
                light.intensity = 0f;
                light.spotAngle = FloodBeamAngle;
                light.innerSpotAngle = FloodBeamAngle * 0.55f;
                light.range = FloodBeamLength;
                // Metal-halide / LED floods: a cool white.
                light.useColorTemperature = true;
                light.colorTemperature = 5200f;
                data.shapeRadius = 0.6f;
                bool shadowed = marker.size != null && marker.size.Length > 1 && marker.size[1] > 0.5f;
                data.EnableShadows(shadowed);
                if (shadowed)
                {
                    data.SetShadowResolution(1024);
                }

                light.enabled = false;
                lights.Add(light);
                intensities.Add((marker.size != null && marker.size.Length > 0 ? marker.size[0] * 1e6f : 2e6f) * FloodlightGain);

                var beam = new GameObject("Beam");
                beam.transform.SetParent(lamp.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = LaunchSiteContentBuilder.BeamMesh(FloodBeamAngle, FloodBeamLength);
                var renderer = beam.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = LaunchSiteContentBuilder.BeamMaterial();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                beams.Add(renderer);
            }

            if (lights.Count == 0)
            {
                return;
            }

            var view = root.gameObject.AddComponent<FloodlightsView>();
            ContentUtil.WriteList(view, "_lights", lights.ToArray());
            ContentUtil.WriteList(view, "_beams", beams.ToArray());
            var serialized = new SerializedObject(view);
            SerializedProperty full = serialized.FindProperty("_fullIntensity");
            full.arraySize = intensities.Count;
            for (int i = 0; i < intensities.Count; i++)
            {
                full.GetArrayElementAtIndex(i).floatValue = intensities[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A floodlight's beam: full cone angle, degrees, and how far its light and shaft reach, m.</summary>
        internal const float FloodBeamAngle = 34f, FloodBeamLength = 900f;

        /// <summary>A sea-level plume core's luminance side on, nits: the plume views' and the launch look's exposure meter's one home.</summary>
        internal const float SeaLevelPlumeLuminance = 220000f;

        /// <summary>The floodlight banks' intensity over the markers' nominal MCd: each marker is a bank of several lamps.</summary>
        const float FloodlightGain = 3f;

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

        internal static void MakeAddressable(UnityEngine.Object prefab, string address)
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
