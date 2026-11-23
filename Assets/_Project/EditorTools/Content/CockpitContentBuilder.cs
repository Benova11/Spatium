using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Spatium.Gameplay.Cockpit;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The cockpit's generated content (Sprint 5 T6; return UX §11): for each gate-passed interior (<c>Art/Interiors/&lt;id&gt;/</c>: FBX,
    /// baked textures, the <c>.part.json</c> sidecar written by <c>tools/blender</c>) the HDRP materials (main Lit, glass transparent
    /// without shadows), an addressable prefab (<c>Interiors/&lt;id&gt;</c>) with its <see cref="CockpitInteriorView"/> wired — eye, lamps,
    /// G needles, chute-arm lever, hand controller, the display quads on their markers showing the displays' RenderTextures, the
    /// floodlights and the (dark) plasma light — and the cockpit settings listing it under its host part. Also the displays'
    /// RenderTextures and panel settings (the scene's <c>CockpitPanelView</c> renders into them). Regenerates prefabs and materials on
    /// each run; the settings asset keeps its tuned numbers.
    /// </summary>
    public static class CockpitContentBuilder
    {
        const string InteriorsRoot = "Assets/_Project/Art/Interiors";
        const string PrefabRoot = "Assets/_Project/Prefabs/Interiors";
        const string CockpitUi = "Assets/_Project/UI/Cockpit/";
        const string Generated = CockpitUi + "Generated/";

        public const string SettingsPath = "Assets/_Project/ScriptableObjects/Config/CockpitSettings.asset";

        /// <summary>The displays, left to right, then the event timer: marker, document, RenderTexture size.</summary>
        public static readonly (string Marker, string Uxml, int Width, int Height)[] Displays =
        {
            ("display_left", CockpitUi + "CockpitDisplayLeft.uxml", 560, 420),
            ("display_centre", CockpitUi + "CockpitDisplayCentre.uxml", 560, 420),
            ("display_right", CockpitUi + "CockpitDisplayRight.uxml", 560, 420),
            ("display_timer", CockpitUi + "CockpitTimer.uxml", 512, 128),
        };

        /// <summary>The lamps' art names in <see cref="CockpitLamp"/> order.</summary>
        static readonly string[] LampNames = { "lamp_master_alarm", "lamp_master_caution", "lamp_contact", "lamp_drogue", "lamp_main", "lamp_stage" };

        public static string PanelSettingsPath(int display) => $"{Generated}{Displays[display].Marker}.asset";

        static string RenderTexturePath(int display) => $"{Generated}{Displays[display].Marker}.renderTexture";

        static string DisplayMaterialPath(int display) => $"{Generated}{Displays[display].Marker}.mat";

        static string DisplayQuadPath(int display) => $"{Generated}{Displays[display].Marker}_quad.asset";

        [MenuItem("Spatium/Content/Build cockpit")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(Generated);
            var textures = new RenderTexture[Displays.Length];
            for (int i = 0; i < Displays.Length; i++)
            {
                textures[i] = BuildRenderTexture(i);
                // Both the sandbox scene's panel settings and the interior prefab's display materials use it: addressable on its own,
                // it is one asset in one bundle both depend on (a player build would otherwise give each bundle its own copy, and the
                // displays would show a texture nothing renders into).
                ArtImportBuilder.MakeAddressable(textures[i], $"Interiors/Displays/{Displays[i].Marker}");
                BuildPanelSettings(i, textures[i]);
            }

            var interiors = new List<CockpitInteriorEntry>();
            if (AssetDatabase.IsValidFolder(InteriorsRoot))
            {
                foreach (string folder in AssetDatabase.GetSubFolders(InteriorsRoot))
                {
                    string id = Path.GetFileName(folder);
                    string sidecarPath = $"{folder}/{id}.part.json";
                    if (!File.Exists(sidecarPath) || !File.Exists($"{folder}/{id}.fbx"))
                    {
                        continue;
                    }

                    JObject sidecar = JObject.Parse(File.ReadAllText(sidecarPath));
                    string host = (string)sidecar["mechanism"]?["host"];
                    GameObject prefab = BuildPrefab(folder, id, sidecar, textures);
                    string address = $"Interiors/{id}";
                    ArtImportBuilder.MakeAddressable(prefab, address);
                    if (!string.IsNullOrEmpty(host))
                    {
                        interiors.Add(new CockpitInteriorEntry { partId = host, address = address });
                    }
                }
            }

            var settings = ContentUtil.LoadOrCreateSettings<CockpitSettings>(SettingsPath);
            settings.EditorAuthorInteriors(interiors);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CockpitContentBuilder] {interiors.Count} cockpit interior(s) built.");
        }

        static RenderTexture BuildRenderTexture(int display)
        {
            string path = RenderTexturePath(display);
            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (texture != null && texture.width == Displays[display].Width && texture.height == Displays[display].Height)
            {
                return texture;
            }

            if (texture != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            // sRGB: UI Toolkit writes gamma-encoded colours; the display material samples the texture as its emission map.
            texture = new RenderTexture(Displays[display].Width, Displays[display].Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = Displays[display].Marker,
                useMipMap = true,
                autoGenerateMips = true,
                anisoLevel = 4,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        static void BuildPanelSettings(int display, RenderTexture target)
        {
            var panel = ContentUtil.LoadOrCreate<PanelSettings>(PanelSettingsPath(display), out _);
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(UiContentBuilder.ThemePath)
                ?? throw new InvalidOperationException($"Theme not found: {UiContentBuilder.ThemePath}");
            panel.textSettings = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(UiContentBuilder.TextSettingsPath);
            panel.targetTexture = target;
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.scale = 1f;
            panel.clearColor = true;
            panel.colorClearValue = Color.black;
            panel.sortingOrder = -10 - display;
            EditorUtility.SetDirty(panel);
        }

        static GameObject BuildPrefab(string folder, string id, JObject sidecar, RenderTexture[] textures)
        {
            ArtImportBuilder.ConfigureModel($"{folder}/{id}.fbx");
            (Material main, Material glass) = BuildMaterials(folder, id, sidecar);

            var root = new GameObject(id);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{id}.fbx"));
                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                // As the parts (ArtImportBuilder): the FBX arrives as Blender (x, y, z) -> (-x, z, -y); half a turn about the stack axis
                // makes it the part frame's (x, z, y), so the interior sits on its host part's art at identity.
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] shared = renderer.sharedMaterials;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        shared[i] = shared[i] != null && shared[i].name.EndsWith("_glass", StringComparison.Ordinal) ? glass : main;
                    }

                    renderer.sharedMaterials = shared;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }

                var view = root.AddComponent<CockpitInteriorView>();
                var transforms = new Dictionary<string, Transform>(StringComparer.Ordinal);
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                {
                    transforms[t.name] = t;
                }

                Dictionary<string, JObject> markers = Markers(sidecar);
                JObject eye = markers["eye_commander"];
                Vector3 eyePosition = Point(eye["position"]);
                Quaternion eyeRotation = Quaternion.LookRotation(Direction(eye["direction"]), Direction(eye["up"]));
                (Renderer[] lampRenderers, int[] lampOf) = Lamps(transforms);
                JObject mechanism = (JObject)sidecar["mechanism"];
                JObject dial = (JObject)mechanism["g_meter"];
                float[] dialScale = { (float)dial["min_g"], (float)dial["max_g"], (float)dial["start_deg"], (float)dial["sweep_deg"] };
                Renderer[] displays = BuildDisplays(root.transform, markers, textures);
                Light[] floods = BuildFloods(root.transform, markers);
                Light[] panelFloods = System.Array.FindAll(floods, l => l.name.StartsWith("Panel", StringComparison.Ordinal));
                Light[] cabinFloods = System.Array.FindAll(floods, l => l.name.StartsWith("Cabin", StringComparison.Ordinal));
                Light plasma = BuildPlasmaLight(root.transform, eyePosition);
                view.EditorAuthor(eyePosition, eyeRotation, lampRenderers, lampOf, dialScale, displays, panelFloods, cabinFloods, plasma);
                (Light[] fills, Vector3[] inward, float[] areas) = BuildWindowFills(root.transform, markers);
                view.EditorAuthorWindows(fills, inward, areas);

                JObject chute = (JObject)mechanism["chute_arm"];
                JObject stick = (JObject)mechanism["hand_controller"];
                view.EditorAuthorJoints(
                    Hinges(root.transform, transforms, "g_needle", dial["axis"]),
                    Hinges(root.transform, transforms, "g_needle_max", dial["axis"]),
                    Hinges(root.transform, transforms, (string)chute["object"], chute["axis"]),
                    (float)chute["on_deg"],
                    Hinges(root.transform, transforms, (string)stick["object"], stick["pitch_axis"]),
                    Axes(root.transform, transforms, (string)stick["object"], stick["roll_axis"]),
                    Axes(root.transform, transforms, (string)stick["object"], stick["yaw_axis"]),
                    (float)stick["max_deg"]);
                view.SetChuteArm(false);
                view.SetGMeter(1f, 1f);

                string path = $"{PrefabRoot}/{id}.prefab";
                Directory.CreateDirectory(PrefabRoot);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static (Material Main, Material Glass) BuildMaterials(string folder, string id, JObject sidecar)
        {
            JObject tex = (JObject)sidecar["textures"];
            Texture baseColour = ArtImportBuilder.ImportPartTexture($"{folder}/{(string)tex["BaseColor"]}", TextureImporterType.Default, true);
            Texture normal = ArtImportBuilder.ImportPartTexture($"{folder}/{(string)tex["Normal"]}", TextureImporterType.NormalMap, false);
            Texture mask = ArtImportBuilder.ImportPartTexture($"{folder}/{(string)tex["MaskMap"]}", TextureImporterType.Default, false);
            string emissivePath = (string)tex["Emissive"];
            Texture emissive = string.IsNullOrEmpty(emissivePath) ? null : ArtImportBuilder.ImportPartTexture($"{folder}/{emissivePath}", TextureImporterType.Default, true);

            Material main = LoadOrCreateMaterial($"{folder}/{id}_main.mat", "HDRP/Lit");
            main.SetTexture("_BaseColorMap", baseColour);
            main.SetColor("_BaseColor", Color.white);
            main.SetTexture("_NormalMap", normal);
            main.SetFloat("_NormalScale", 1f);
            main.SetTexture("_MaskMap", mask);
            main.SetFloat("_Metallic", 1f);
            main.SetFloat("_Smoothness", 1f);
            main.SetFloat("_SmoothnessRemapMin", 0f);
            main.SetFloat("_SmoothnessRemapMax", 1f);
            main.SetFloat("_AORemapMin", 0f);
            // An enclosed cabin takes the sky's light only through two small windows: HDRP's ambient (an open-sky probe) is mostly
            // occluded here; the windows' bounce and the Sun's patches carry the room (CockpitDaylightPresenter).
            main.SetFloat("_AORemapMax", 0.38f);
            if (emissive != null)
            {
                // The lamps' legends and lenses: where they glow; how bright is the view's (per lamp, through a property block).
                main.SetTexture("_EmissiveColorMap", emissive);
                main.SetFloat("_UseEmissiveIntensity", 0f);
                main.SetColor("_EmissiveColor", Color.black);
            }

            HDMaterial.ValidateMaterial(main);
            EditorUtility.SetDirty(main);

            Material glass = LoadOrCreateMaterial($"{folder}/{id}_glass.mat", "HDRP/Lit");
            glass.SetFloat("_SurfaceType", 1f);
            glass.SetFloat("_BlendMode", 0f);
            glass.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.66f, 0.08f));
            glass.SetFloat("_Metallic", 0f);
            glass.SetFloat("_Smoothness", 0.96f);
            glass.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.ValidateMaterial(glass);
            // The panes let the Sun in: they cast no shadow (the liner around them does, through its real openings).
            glass.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(glass);
            return (main, glass);
        }

        static Material LoadOrCreateMaterial(string path, string shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        /// <summary>
        /// The display quads on their markers (centre 1 mm proud of the bezel well, facing the eye), each showing its RenderTexture as
        /// emission on a near-black glossy screen. The emission's strength and exposure weight are the view's (panel lighting).
        /// </summary>
        static Renderer[] BuildDisplays(Transform root, Dictionary<string, JObject> markers, RenderTexture[] textures)
        {
            var renderers = new Renderer[Displays.Length];
            for (int i = 0; i < Displays.Length; i++)
            {
                JObject marker = markers[Displays[i].Marker];
                var size = (JArray)marker["size"];
                var quad = new GameObject("Display " + Displays[i].Marker.Substring("display_".Length));
                quad.transform.SetParent(root, false);
                quad.transform.localPosition = Point(marker["position"]);
                quad.transform.localRotation = Quaternion.LookRotation(-Direction(marker["direction"]), Direction(marker["up"]));
                quad.AddComponent<MeshFilter>().sharedMesh = DisplayQuad(i, (float)size[0], (float)size[1]);
                var renderer = quad.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = DisplayMaterial(i, textures[i]);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderers[i] = renderer;
            }

            return renderers;
        }

        /// <summary>A quad in its XY plane, front face towards −Z (towards the viewer), UV 0–1 the right way up.</summary>
        static Mesh DisplayQuad(int display, float width, float height)
        {
            string path = DisplayQuadPath(display);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created)
            {
                mesh = new Mesh { name = Displays[display].Marker + "_quad" };
            }

            float w = width * 0.5f, h = height * 0.5f;
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(-w, -h, 0f), new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, -h, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material DisplayMaterial(int display, RenderTexture texture)
        {
            Material material = LoadOrCreateMaterial(DisplayMaterialPath(display), "HDRP/Lit");
            material.SetColor("_BaseColor", new Color(0.012f, 0.014f, 0.016f, 1f));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.6f);
            material.SetTexture("_EmissiveColorMap", texture);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetColor("_EmissiveColor", Color.white);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The panel floodlights on their markers (beam = direction): warm spots, no shadows, lumens set by the view.</summary>
        static Light[] BuildFloods(Transform root, Dictionary<string, JObject> markers)
        {
            var floods = new List<Light>();
            for (int k = 0; markers.TryGetValue($"light_flood_{k}", out JObject marker); k++)
            {
                var go = new GameObject(k < 3 ? $"Panel Flood {k}" : $"Cabin Flood {k}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = Point(marker["position"]);
                go.transform.localRotation = Quaternion.LookRotation(Direction(marker["direction"]), Vector3.up);
                Light light = AddLight(go, LightType.Spot);
                light.spotAngle = k < 3 ? 100f : 115f;
                light.range = 2.5f;
                light.colorTemperature = k < 3 ? 3800f : 4500f;
                light.intensity = 0f;
                if (k >= 3)
                {
                    // The cabin floods light the room: the couches and the crew's shadows fall on the panel.
                    HDAdditionalLightData data = go.GetComponent<HDAdditionalLightData>();
                    data.EnableShadows(true);
                    // Sharp enough for the puffed soft goods not to self-shadow in blocks (camouflage), biased off their curves.
                    data.SetShadowResolutionOverride(true);
                    data.SetShadowResolution(1024);
                    data.normalBias = 1.2f;
                    data.slopeBias = 0.7f;
                }
                floods.Add(light);
            }

            return floods.ToArray();
        }

        /// <summary>
        /// The daylight bounce (CockpitDaylightPresenter): one shadowless point light a little inside each window (<c>window_&lt;n&gt;</c>
        /// markers: centre, direction into the cabin, size), its flux set each frame from what comes in; and the windows' normals and areas.
        /// </summary>
        static (Light[] Fills, Vector3[] Inward, float[] Areas) BuildWindowFills(Transform root, Dictionary<string, JObject> markers)
        {
            var fills = new List<Light>();
            var inward = new List<Vector3>();
            var areas = new List<float>();
            for (int k = 0; markers.TryGetValue($"window_{k}", out JObject marker); k++)
            {
                Vector3 normal = Direction(marker["direction"]).normalized;
                var size = (JArray)marker["size"];
                var go = new GameObject($"Window Fill {k}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = Point(marker["position"]) + normal * 0.25f;
                Light light = AddLight(go, LightType.Point);
                light.range = 3.2f;
                light.useColorTemperature = false;
                light.intensity = 0f;
                light.enabled = false;
                fills.Add(light);
                inward.Add(normal);
                areas.Add((float)size[0] * (float)size[1]);
            }

            if (fills.Count == 0)
            {
                Debug.LogWarning("[CockpitContentBuilder] The interior has no window_<n> markers: no daylight bounce.");
            }

            return (fills.ToArray(), inward.ToArray(), areas.ToArray());
        }

        /// <summary>
        /// The entry plasma's glow through the windows (CockpitPlasmaLightPresenter): a spot outside the forward windows, aimed at the eye,
        /// with shadows — the liner stops it, so it reaches the cabin only through the window openings.
        /// </summary>
        static Light BuildPlasmaLight(Transform root, Vector3 eye)
        {
            var go = new GameObject("Plasma Light");
            go.transform.SetParent(root, false);
            // Part frame (x, z, y): 1.1 m out on the crew side (+Y in Blender is +Z here), at the windows' height, aimed at the eye.
            var outside = new Vector3(0f, 1.42f, 1.1f);
            go.transform.localPosition = outside;
            go.transform.localRotation = Quaternion.LookRotation(eye - outside, Vector3.up);
            Light light = AddLight(go, LightType.Spot);
            light.spotAngle = 70f;
            light.range = 4f;
            light.useColorTemperature = false;
            light.color = new Color(1f, 0.55f, 0.22f);
            light.intensity = 0f;
            light.enabled = false;
            HDAdditionalLightData data = go.GetComponent<HDAdditionalLightData>();
            data.EnableShadows(true);
            data.SetShadowResolution(512);
            return light;
        }

        static Light AddLight(GameObject go, LightType type)
        {
            var light = go.AddComponent<Light>();
            light.type = type;
            var data = go.AddComponent<HDAdditionalLightData>();
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
            light.type = type;
            light.lightUnit = LightUnit.Lumen;
            light.useColorTemperature = true;
            data.EnableShadows(false);
            return light;
        }

        static (Renderer[] Renderers, int[] LampOf) Lamps(Dictionary<string, Transform> transforms)
        {
            var renderers = new List<Renderer>();
            var lampOf = new List<int>();
            for (int lamp = 0; lamp < LampNames.Length; lamp++)
            {
                for (int lod = 0; transforms.TryGetValue($"{LampNames[lamp]}_LOD{lod}", out Transform t); lod++)
                {
                    if (t.TryGetComponent(out Renderer renderer))
                    {
                        renderers.Add(renderer);
                        lampOf.Add(lamp);
                    }
                }
            }

            return (renderers.ToArray(), lampOf.ToArray());
        }

        /// <summary>Every LOD of a moving piece with its rest rotation and its hinge axis (sidecar, Blender part space) in its parent's space.</summary>
        static CockpitInteriorView.Hinge[] Hinges(Transform root, Dictionary<string, Transform> transforms, string piece, JToken axis)
        {
            var hinges = new List<CockpitInteriorView.Hinge>();
            for (int lod = 0; transforms.TryGetValue($"{piece}_LOD{lod}", out Transform t); lod++)
            {
                hinges.Add(new CockpitInteriorView.Hinge { transform = t, rest = t.localRotation, axis = AxisInParent(root, t, axis) });
            }

            if (hinges.Count == 0)
            {
                Debug.LogWarning($"[CockpitContentBuilder] no '{piece}_LOD0' in the model: it does not move.");
            }

            return hinges.ToArray();
        }

        static Vector3[] Axes(Transform root, Dictionary<string, Transform> transforms, string piece, JToken axis)
        {
            var axes = new List<Vector3>();
            for (int lod = 0; transforms.TryGetValue($"{piece}_LOD{lod}", out Transform t); lod++)
            {
                axes.Add(AxisInParent(root, t, axis));
            }

            return axes.ToArray();
        }

        /// <summary>
        /// A right-handed hinge axis in Blender part space as the axis in <paramref name="piece"/>'s parent space about which
        /// <c>Quaternion.AngleAxis</c> turns the same way. Blender (x, y, z) is the prefab root's (x, z, y), a reflection, which reverses
        /// the turn's sense; the sign is checked numerically on a vector across the axis rather than assumed.
        /// </summary>
        static Vector3 AxisInParent(Transform root, Transform piece, JToken axisToken)
        {
            Vector3 axis = Raw(axisToken).normalized;
            Vector3 across = Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 turned = RightHanded(across, axis, 30f);
            Vector3 mappedAxis = Swizzle(axis), mappedAcross = Swizzle(across), mappedTurned = Swizzle(turned);
            float sign = Vector3.Dot(Quaternion.AngleAxis(30f, mappedAxis) * mappedAcross, mappedTurned) > 0.99f ? 1f : -1f;
            Vector3 inRoot = sign * mappedAxis;
            return piece.parent.InverseTransformDirection(root.TransformDirection(inRoot)).normalized;
        }

        /// <summary>Rodrigues' rotation, right-handed (Blender's sense).</summary>
        static Vector3 RightHanded(Vector3 v, Vector3 k, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return v * Mathf.Cos(a) + RightCross(k, v) * Mathf.Sin(a) + k * (Vector3.Dot(k, v) * (1f - Mathf.Cos(a)));
        }

        static Vector3 RightCross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

        static Dictionary<string, JObject> Markers(JObject sidecar)
        {
            var markers = new Dictionary<string, JObject>(StringComparer.Ordinal);
            foreach (JToken marker in (JArray)sidecar["markers"])
            {
                markers[(string)marker["name"]] = (JObject)marker;
            }

            return markers;
        }

        /// <summary>A sidecar point (Blender part space) in the prefab root's space: (x, y, z) -> (x, z, y).</summary>
        static Vector3 Point(JToken token) => Swizzle(Raw(token));

        static Vector3 Direction(JToken token) => Swizzle(Raw(token)).normalized;

        static Vector3 Raw(JToken token)
        {
            var a = (JArray)token;
            return new Vector3((float)a[0], (float)a[1], (float)a[2]);
        }

        static Vector3 Swizzle(Vector3 v) => new Vector3(v.x, v.z, v.y);
    }
}
