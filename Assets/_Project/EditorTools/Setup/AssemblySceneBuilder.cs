using System.Collections.Generic;
using System.IO;
using Spatium.App;
using Spatium.EditorTools.Content;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Setup
{
    /// <summary>
    /// Writes the assembly scene from scratch (vehicle-assembly UX spec §2.2): an integration hall built from generated
    /// meshes — a concrete floor with a 1 m grid and painted markings, the integration stand at the datum, ribbed walls with
    /// columns, girts and wall catwalks, a tall telescopic door, roof trusses with light strips, crane rails and a bridge
    /// crane, two access gantries with catwalk arms — lit by rectangle area lights under the trusses and wall floodlights,
    /// with a fixed-exposure interior volume (SSAO, gradient-sky fill) and a real-time reflection probe. Then the camera and
    /// the scope. Generated artefact: change this builder, not the scene. Sizes come from <see cref="AssemblyHallSettings"/>.
    /// </summary>
    public static class AssemblySceneBuilder
    {
        const string Config = "Assets/_Project/ScriptableObjects/Config/";
        public const string HallSettingsPath = Config + "AssemblyHallSettings.asset";
        public const string CameraSettingsPath = Config + "AssemblyCameraSettings.asset";
        public const string PresentationSettingsPath = Config + "AssemblyPresentationSettings.asset";
        public const string InteractionSettingsPath = Config + "AssemblyInteractionSettings.asset";
        public const string VolumeProfilePath = "Assets/_Project/Settings/Hall/AssemblyHall.asset";
        const string Art = "Assets/_Project/Art/Hall/";
        const string Meshes = Art + "Generated/";

        /// <summary>Fixed exposure inside the hall, EV100 (an industrial high bay at roughly 600–900 lux).</summary>
        const float HallExposure = 10.4f;

        static readonly Color Concrete = new Color(0.8f, 0.8f, 0.8f);
        static readonly Color Cladding = new Color(0.30f, 0.33f, 0.37f);
        static readonly Color DoorCladding = new Color(0.55f, 0.57f, 0.58f);
        static readonly Color Steel = new Color(0.56f, 0.58f, 0.6f);
        static readonly Color DarkSteel = new Color(0.17f, 0.19f, 0.21f);
        static readonly Color Grating = new Color(0.32f, 0.33f, 0.33f);
        static readonly Color SafetyYellow = new Color(0.86f, 0.64f, 0.06f);
        static readonly Color Asphalt = new Color(0.09f, 0.09f, 0.095f);
        static readonly Color RoofDeck = new Color(0.22f, 0.24f, 0.26f);

        sealed class Materials
        {
            public Material Floor, Apron, Paint, Wall, Door, Steel, Dark, Grating, Railing, Roof, Crane, LightStrip;
        }

        public static void Build(string scenePath)
        {
            Seed<AssemblyHallSettings>(HallSettingsPath);
            Seed<AssemblyCameraSettings>(CameraSettingsPath);
            Seed<AssemblyInteractionSettings>(InteractionSettingsPath);
            BuildPresentationContent(Seed<AssemblyPresentationSettings>(PresentationSettingsPath));
            BuildVolumeProfile();
            AssetDatabase.SaveAssets();

            // Everything the scene references is loaded after NewScene: opening a scene unloads assets nothing holds natively,
            // which would leave references taken before it pointing at destroyed objects.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var hall = AssetDatabase.LoadAssetAtPath<AssemblyHallSettings>(HallSettingsPath);
            var cameraSettings = AssetDatabase.LoadAssetAtPath<AssemblyCameraSettings>(CameraSettingsPath);
            var interaction = AssetDatabase.LoadAssetAtPath<AssemblyInteractionSettings>(InteractionSettingsPath);
            var presentation = AssetDatabase.LoadAssetAtPath<AssemblyPresentationSettings>(PresentationSettingsPath);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            Materials materials = BuildMaterials();

            var root = new GameObject("Hall");
            AssemblyHallView hallView = root.AddComponent<AssemblyHallView>();
            BuildFloor(root.transform, hall, materials);
            GameObject[] walls = BuildWalls(root.transform, hall, materials);
            (GameObject roof, GameObject bay) = BuildRoof(root.transform, hall, materials);
            BuildGantries(root.transform, hall, materials);
            BuildLights(root.transform, hall);
            GameObject openSky = BuildOpenSky(root.transform, hall);
            ContentUtil.Write(hallView, ("_roof", roof), ("_roofBay", bay), ("_openSky", openSky));
            ContentUtil.WriteList(hallView, "_walls", walls);

            var volumeObject = new GameObject("Hall Volume");
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            var probeObject = new GameObject("Hall Reflection Probe");
            probeObject.transform.position = new Vector3(0f, (hall.ClearHeight + 10f) * 0.5f, 0f);
            probeObject.AddComponent<ReflectionProbe>();
            var probe = probeObject.AddComponent<HDAdditionalReflectionData>();
            probe.mode = ProbeSettings.Mode.Realtime;
            probe.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            InfluenceVolume influence = probe.influenceVolume;
            influence.shape = InfluenceShape.Box;
            influence.boxSize = new Vector3(hall.HalfWidth * 2f, hall.ClearHeight + 10f, hall.HalfWidth * 2f);

            var cameraObject = new GameObject("Assembly Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = cameraSettings.VerticalFieldOfView;
            cameraObject.AddComponent<HDAdditionalCameraData>();
            cameraObject.AddComponent<AudioListener>();
            var cameraView = cameraObject.AddComponent<CameraView>();
            ContentUtil.Write(cameraView, ("_camera", camera));

            var designRoot = new GameObject("Design").AddComponent<VehicleRoot>();

            var screenObject = new GameObject("Assembly Screen");
            var screenDocument = screenObject.AddComponent<UnityEngine.UIElements.UIDocument>();
            screenDocument.panelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(UiContentBuilder.PanelSettingsPath);
            screenDocument.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(UiContentBuilder.AssemblyScreenPath);
            var screen = screenObject.AddComponent<Spatium.UI.Assembly.AssemblyScreenView>();
            ContentUtil.Write(screen, ("_document", screenDocument));

            var scope = new GameObject("AssemblyLifetimeScope").AddComponent<AssemblyLifetimeScope>();
            ContentUtil.Write(scope,
                ("_partLibrary", AssetDatabase.LoadAssetAtPath<PartLibraryAsset>(VehicleContentBuilder.PartLibraryPath)),
                ("_universe", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Bodies.UniverseAsset>(UniverseContentBuilder.UniversePath)),
                ("_hallSettings", hall), ("_cameraSettings", cameraSettings), ("_presentation", presentation), ("_interaction", interaction),
                ("_flightControl", AssetDatabase.LoadAssetAtPath<Spatium.Gameplay.Flight.FlightControlSettings>(VehicleContentBuilder.FlightControlPath)),
                ("_camera", cameraView), ("_hall", hallView), ("_designRoot", designRoot), ("_screen", screen));

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        // ---------------------------------------------------------------- content

        static T Seed<T>(string path) where T : ScriptableObject
        {
            T asset = ContentUtil.LoadOrCreate<T>(path, out bool created);
            if (!created && ContentUtil.Force)
            {
                T seed = ScriptableObject.CreateInstance<T>();
                EditorUtility.CopySerialized(seed, asset);
                Object.DestroyImmediate(seed);
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        static Materials BuildMaterials()
        {
            Texture2D floor = HallTextures.Floor(Art + "HallFloor.png");
            Texture2D cladding = HallTextures.Cladding(Art + "HallCladding.png");
            return new Materials
            {
                Floor = Lit("HallFloor", Concrete, 0.32f, 0f, floor),
                Apron = Lit("HallApron", Asphalt, 0.2f, 0f, null),
                Paint = Lit("HallPaintYellow", SafetyYellow, 0.45f, 0f, null),
                // Low metalness: the strips' grazing specular on a half-metal wall clipped to white near the roof.
                Wall = Lit("HallWall", Cladding, 0.38f, 0.2f, cladding),
                Door = Lit("HallDoor", DoorCladding, 0.45f, 0.4f, cladding),
                Steel = Lit("HallSteel", Steel, 0.45f, 0.1f, null),
                Dark = Lit("HallDarkSteel", DarkSteel, 0.4f, 0.3f, null),
                Grating = Lit("HallGrating", Grating, 0.35f, 0.6f, null),
                Railing = Lit("HallRailing", SafetyYellow, 0.5f, 0.1f, null),
                Roof = Lit("HallRoof", RoofDeck, 0.3f, 0.3f, cladding),
                Crane = Lit("HallCrane", new Color(0.83f, 0.6f, 0.08f), 0.5f, 0.2f, null),
                LightStrip = Emissive("HallLightStrip", new Color(1f, 0.97f, 0.92f), 12000f),
            };
        }

        static Material Lit(string name, Color colour, float smoothness, float metallic, Texture texture)
        {
            Material material = LoadOrCreateMaterial(name, "HDRP/Lit");
            material.SetColor("_BaseColor", colour);
            material.SetTexture("_BaseColorMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Emissive(string name, Color colour, float nits)
        {
            Material material = LoadOrCreateMaterial(name, "HDRP/Lit");
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", 0.5f);
            HDMaterial.SetUseEmissiveIntensity(material, true);
            HDMaterial.SetEmissiveColor(material, colour);
            HDMaterial.SetEmissiveIntensity(material, nits, EmissiveIntensityUnit.Nits);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material LoadOrCreateMaterial(string name, string shader)
        {
            string path = Art + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(Art);
                material = new Material(Shader.Find(shader)) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        /// <summary>The ghost materials, the node marker (a flat ring) and the pick collider's cylinder (UX §4, §7).</summary>
        static void BuildPresentationContent(AssemblyPresentationSettings presentation)
        {
            Material ghost = Ghost("AssemblyGhost", new Color(0.357f, 0.761f, 0.812f, 0.42f));
            Material ghostBad = Ghost("AssemblyGhostIncompatible", new Color(0.89f, 0.651f, 0.231f, 0.42f));

            Material marker = LoadOrCreateMaterial("AssemblyNodeMarker", "HDRP/Unlit");
            marker.SetColor("_UnlitColor", Color.white);
            HDMaterial.SetSurfaceType(marker, true);
            marker.SetFloat("_CullMode", (float)CullMode.Off);
            marker.SetFloat("_CullModeForward", (float)CullMode.Off);
            marker.SetFloat("_DoubleSidedEnable", 1f);
            marker.SetFloat("_ZTestDepthEqualForOpaque", (float)CompareFunction.LessEqual);
            marker.SetFloat("_ZTestTransparent", (float)CompareFunction.Always);
            HDMaterial.ValidateMaterial(marker);
            EditorUtility.SetDirty(marker);

            var ring = new HallMeshBuilder();
            // A unit-diameter ring in the XZ plane (normal +Y): the presenter scales it to the node's diameter and turns +Y to the node direction.
            ring.Disc(Vector3.zero, 0.42f, 0.5f, 48, true);
            ring.Disc(Vector3.zero, 0.42f, 0.5f, 48, false);
            Mesh ringMesh = SaveMesh(ring, "NodeMarker");

            // A plain grey for parts whose art is missing (a craft file's placeholder part, a part not yet modelled).
            Material placeholder = Lit("AssemblyPartPlaceholder", new Color(0.6f, 0.6f, 0.6f), 0.35f, 0f, null);

            if (presentation.NodeMarkerMesh == null || ContentUtil.Force || presentation.PickCylinderMesh == null || presentation.PlaceholderMaterial == null)
            {
                ContentUtil.Write(presentation,
                    ("_ghostMaterial", ghost), ("_ghostIncompatibleMaterial", ghostBad),
                    ("_nodeMarkerMesh", ringMesh), ("_nodeMarkerMaterial", marker),
                    ("_pickCylinderMesh", Resources.GetBuiltinResource<Mesh>("Cylinder.fbx")),
                    ("_placeholderMaterial", placeholder));
            }
        }

        static Material Ghost(string name, Color colour)
        {
            Material material = LoadOrCreateMaterial(name, "HDRP/Lit");
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", 0.6f);
            material.SetFloat("_Metallic", 0f);
            HDMaterial.SetSurfaceType(material, true);
            HDMaterial.SetUseEmissiveIntensity(material, true);
            HDMaterial.SetEmissiveColor(material, new Color(colour.r, colour.g, colour.b));
            HDMaterial.SetEmissiveIntensity(material, 20f, EmissiveIntensityUnit.Nits);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void BuildVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(VolumeProfilePath)!);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var environment = Add<VisualEnvironment>(profile);
            environment.skyType.Override((int)SkyType.Gradient);
            environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);

            // Soft fill from every direction, standing in for the light the hall's walls and floor bounce around.
            var sky = Add<GradientSky>(profile);
            sky.top.Override(new Color(0.46f, 0.5f, 0.56f));
            sky.middle.Override(new Color(0.40f, 0.41f, 0.42f));
            sky.bottom.Override(new Color(0.30f, 0.29f, 0.28f));
            sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
            sky.multiplier.Override(110f);

            var exposure = Add<Exposure>(profile);
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(HallExposure);

            var ao = Add<ScreenSpaceAmbientOcclusion>(profile);
            ao.intensity.Override(1.4f);
            ao.radius.Override(3f);
            ao.directLightingStrength.Override(0.25f);

            var shadows = Add<HDShadowSettings>(profile);
            shadows.maxShadowDistance.Override(600f);

            var tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = Add<Bloom>(profile);
            bloom.intensity.Override(0.08f);
            bloom.threshold.Override(1.2f);

            EditorUtility.SetDirty(profile);
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ---------------------------------------------------------------- geometry

        /// <summary>Per-material mesh batches of one hall group, written out as one renderer each.</summary>
        sealed class Group
        {
            readonly Dictionary<Material, HallMeshBuilder> _batches = new Dictionary<Material, HallMeshBuilder>();
            readonly string _name;

            public Group(string name)
            {
                _name = name;
            }

            public HallMeshBuilder this[Material material, float uvMetres = 1f]
            {
                get
                {
                    if (!_batches.TryGetValue(material, out HallMeshBuilder builder))
                    {
                        builder = new HallMeshBuilder(uvMetres);
                        _batches[material] = builder;
                    }

                    return builder;
                }
            }

            public GameObject Write(Transform parent)
            {
                var group = new GameObject(_name);
                group.transform.SetParent(parent, false);
                foreach (KeyValuePair<Material, HallMeshBuilder> batch in _batches)
                {
                    if (batch.Value.IsEmpty)
                    {
                        continue;
                    }

                    var part = new GameObject(batch.Key.name);
                    part.transform.SetParent(group.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = SaveMesh(batch.Value, _name + "_" + batch.Key.name);
                    var renderer = part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = batch.Key;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }

                return group;
            }
        }

        static Mesh SaveMesh(HallMeshBuilder builder, string name)
        {
            string path = Meshes + name + ".asset";
            Mesh mesh = builder.ToMesh(name);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                Directory.CreateDirectory(Meshes);
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static void BuildFloor(Transform root, AssemblyHallSettings hall, Materials m)
        {
            float h = hall.HalfWidth;
            var floor = new Group("Floor");
            floor[m.Floor, HallTextures.FloorTileMetres].FloorRect(-h, -h, h, h, 0f);
            floor[m.Apron, 8f].FloorRect(-600f, -600f, 600f, 600f, -0.05f);

            // Painted markings: the stand's keep-out rings, the transport lane to the door with its threshold hatching.
            HallMeshBuilder paint = floor[m.Paint];
            float r = hall.StandRadius;
            paint.Disc(new Vector3(0f, 0.006f, 0f), r + 3.0f, r + 3.3f, 96, true);
            paint.Disc(new Vector3(0f, 0.006f, 0f), r + 3.8f, r + 3.95f, 96, true);
            float lane = 9f;
            paint.FloorRect(-lane - 0.15f, -h, -lane + 0.15f, -(r + 3.3f), 0.006f);
            paint.FloorRect(lane - 0.15f, -h, lane + 0.15f, -(r + 3.3f), 0.006f);
            for (float x = -lane + 1f; x < lane - 0.5f; x += 1.6f)
            {
                paint.Box(new Vector3(x, 0.006f, -h + 3f), new Vector3(0.35f, 0.004f, 3.2f), Quaternion.Euler(0f, 45f, 0f));
            }

            // Bay numbers' plates: a white-ish datum cross under each wall's centre would be clutter; corner bay squares instead.
            foreach (Vector2 corner in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            {
                float cx = corner.x * (h - 6f), cz = corner.y * (h - 6f);
                paint.FloorRect(cx - 3f, cz - 3f, cx - 2.8f, cz + 3f, 0.006f);
                paint.FloorRect(cx + 2.8f, cz - 3f, cx + 3f, cz + 3f, 0.006f);
                paint.FloorRect(cx - 3f, cz - 3f, cx + 3f, cz - 2.8f, 0.006f);
                paint.FloorRect(cx - 3f, cz + 2.8f, cx + 3f, cz + 3f, 0.006f);
            }

            BuildStand(floor, hall, m);
            floor.Write(root);
        }

        /// <summary>The integration stand: a plinth, a dark steel drum, a tread-plate top at the datum with a yellow edge band, and two stairs.</summary>
        static void BuildStand(Group g, AssemblyHallSettings hall, Materials m)
        {
            float r = hall.StandRadius, top = hall.StandPlaneHeight;
            g[m.Dark].Cylinder(Vector3.zero, r + 1.4f, 0.25f, 96);
            g[m.Dark].Cylinder(new Vector3(0f, 0.25f, 0f), r, top - 0.45f, 96);
            g[m.Paint].Cylinder(new Vector3(0f, top - 0.45f, 0f), r + 0.04f, 0.25f, 96);
            g[m.Grating, 0.5f].Cylinder(new Vector3(0f, top - 0.2f, 0f), r, 0.2f, 96);

            // Hold-down points around the plate edge and two stairs (±X).
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                g[m.Steel].Box(new Vector3(Mathf.Cos(a) * (r - 0.7f), top + 0.06f, Mathf.Sin(a) * (r - 0.7f)), new Vector3(0.5f, 0.12f, 0.5f),
                    Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
            }

            foreach (float side in new[] { 1f, -1f })
            {
                int steps = Mathf.CeilToInt(top / 0.25f);
                for (int i = 0; i < steps; i++)
                {
                    float height = top * (i + 1) / steps;
                    float x = side * (r + 0.2f + (steps - i) * 0.3f);
                    g[m.Grating].Box(new Vector3(x, height - 0.04f, 0f), new Vector3(0.3f, 0.08f, 2.4f));
                    g[m.Dark].Box(new Vector3(x, (height - 0.04f) * 0.5f, 1.25f), new Vector3(0.3f, height - 0.04f, 0.1f));
                    g[m.Dark].Box(new Vector3(x, (height - 0.04f) * 0.5f, -1.25f), new Vector3(0.3f, height - 0.04f, 0.1f));
                }

                float x0 = side * (r + 0.2f), x1 = side * (r + 0.2f + steps * 0.3f);
                foreach (float z in new[] { 1.3f, -1.3f })
                {
                    g[m.Railing].Beam(new Vector3(x1, 1.1f, z), new Vector3(x0, top + 1.1f, z), 0.06f);
                    g[m.Railing].Beam(new Vector3(x1, 0f, z), new Vector3(x1, 1.1f, z), 0.06f);
                    g[m.Railing].Beam(new Vector3(x0, top, z), new Vector3(x0, top + 1.1f, z), 0.06f);
                }
            }
        }

        /// <summary>Wall frames: <c>along</c> is the wall's in-plane axis, <c>inward</c> the unit normal towards the hall centre.</summary>
        readonly struct WallFrame
        {
            public WallFrame(Vector3 along, Vector3 inward, float halfWidth)
            {
                Along = along;
                Inward = inward;
                HalfWidth = halfWidth;
            }

            public Vector3 Along { get; }
            public Vector3 Inward { get; }
            public float HalfWidth { get; }

            /// <summary>A point <paramref name="s"/> along the wall, <paramref name="depth"/> in from its inner face, at height <paramref name="y"/>.</summary>
            public Vector3 At(float s, float depth, float y) => Along * s - Inward * (HalfWidth - depth) + Vector3.up * y;

            /// <summary>A box size from its extent along the wall, along the inward normal and up.</summary>
            public Vector3 Size(float along, float inward, float up) =>
                new Vector3(Mathf.Abs(Along.x) * along + Mathf.Abs(Inward.x) * inward, up, Mathf.Abs(Along.z) * along + Mathf.Abs(Inward.z) * inward);
        }

        static GameObject[] BuildWalls(Transform root, AssemblyHallSettings hall, Materials m)
        {
            float h = hall.HalfWidth;
            // +X, −X, +Z, −Z (AssemblyHallView's order). The −Z wall holds the door; ±X carry the crane rails.
            var frames = new[]
            {
                new WallFrame(Vector3.forward, Vector3.left, h),
                new WallFrame(Vector3.forward, Vector3.right, h),
                new WallFrame(Vector3.right, Vector3.back, h),
                new WallFrame(Vector3.right, Vector3.forward, h),
            };
            string[] names = { "Wall +X", "Wall -X", "Wall +Z", "Wall -Z (door)" };
            var walls = new GameObject[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                var group = new Group(names[i]);
                BuildWall(group, frames[i], hall, m, door: i == 3, craneRail: i < 2);
                walls[i] = group.Write(root);
            }

            return walls;
        }

        static void BuildWall(Group g, WallFrame w, AssemblyHallSettings hall, Materials m, bool door, bool craneRail)
        {
            float h = hall.HalfWidth, c = hall.ClearHeight, top = c + 7f;
            const float doorHalf = 18f, doorHeight = 100f;
            HallMeshBuilder slab = g[m.Wall, HallTextures.CladdingTileMetres];
            if (door)
            {
                float side = h + 0.6f - doorHalf;
                slab.Box(w.At(-(doorHalf + side * 0.5f), -0.3f, top * 0.5f), w.Size(side, 0.6f, top));
                slab.Box(w.At(doorHalf + side * 0.5f, -0.3f, top * 0.5f), w.Size(side, 0.6f, top));
                slab.Box(w.At(0f, -0.3f, (doorHeight + top) * 0.5f), w.Size(doorHalf * 2f, 0.6f, top - doorHeight));
                BuildDoor(g, w, m, doorHalf, doorHeight);
            }
            else
            {
                slab.Box(w.At(0f, -0.3f, top * 0.5f), w.Size(2f * h + 1.2f, 0.6f, top));
            }

            // Columns every 10 m, girts at 30/60/90 m, floodlight fittings on alternate columns.
            for (float s = -h + 5f; s <= h - 5f + 0.01f; s += 10f)
            {
                if (door && Mathf.Abs(s) < doorHalf + 1f)
                {
                    continue;
                }

                g[m.Steel].Box(w.At(s, 0.7f, c * 0.5f), w.Size(1.0f, 1.4f, c));
                g[m.Dark].Box(w.At(s, 0.15f, 0.5f), w.Size(1.6f, 0.3f, 1.0f));
            }

            if (door)
            {
                g[m.Steel].Box(w.At(-doorHalf - 0.8f, 0.8f, c * 0.5f), w.Size(1.6f, 1.6f, c));
                g[m.Steel].Box(w.At(doorHalf + 0.8f, 0.8f, c * 0.5f), w.Size(1.6f, 1.6f, c));
                g[m.Steel].Box(w.At(0f, 1.0f, doorHeight + 1.5f), w.Size(doorHalf * 2f + 3.2f, 2.0f, 3.0f));
            }

            foreach (float y in new[] { 30f, 60f, 90f })
            {
                if (door)
                {
                    float side = h - doorHalf;
                    g[m.Steel].Box(w.At(-(doorHalf + side * 0.5f), 0.25f, y), w.Size(side, 0.5f, 0.5f));
                    g[m.Steel].Box(w.At(doorHalf + side * 0.5f, 0.25f, y), w.Size(side, 0.5f, 0.5f));
                    WallCatwalk(g, w, m, -h + 1f, -doorHalf - 1.6f, y);
                    WallCatwalk(g, w, m, doorHalf + 1.6f, h - 1f, y);
                }
                else
                {
                    g[m.Steel].Box(w.At(0f, 0.25f, y), w.Size(2f * h, 0.5f, 0.5f));
                    WallCatwalk(g, w, m, -h + 1f, h - 1f, y);
                }
            }

            if (craneRail)
            {
                float y = c - 12f;
                g[m.Dark].Box(w.At(0f, 2.0f, y), w.Size(2f * h, 1.2f, 1.8f));
                g[m.Steel].Box(w.At(0f, 2.0f, y + 1.0f), w.Size(2f * h, 0.3f, 0.2f));
                for (float s = -h + 5f; s <= h - 5f + 0.01f; s += 10f)
                {
                    g[m.Dark].Box(w.At(s, 1.6f, y - 1.6f), w.Size(0.8f, 1.8f, 1.4f));
                }
            }
        }

        /// <summary>A catwalk along a wall at height <paramref name="y"/>: grating on brackets, yellow railing on its open edge.</summary>
        static void WallCatwalk(Group g, WallFrame w, Materials m, float s0, float s1, float y)
        {
            float length = s1 - s0, mid = (s0 + s1) * 0.5f;
            const float depth0 = 1.4f, width = 2.2f;
            g[m.Grating].Box(w.At(mid, depth0 + width * 0.5f, y - 0.05f), w.Size(length, width, 0.1f));
            g[m.Dark].Box(w.At(mid, depth0 + width - 0.05f, y - 0.25f), w.Size(length, 0.1f, 0.3f));
            float edge = depth0 + width - 0.05f;
            g[m.Railing].Box(w.At(mid, edge, y + 1.1f), w.Size(length, 0.06f, 0.06f));
            g[m.Railing].Box(w.At(mid, edge, y + 0.55f), w.Size(length, 0.04f, 0.04f));
            for (float s = s0; s <= s1 + 0.01f; s += 2.5f)
            {
                g[m.Railing].Box(w.At(s, edge, y + 0.55f), w.Size(0.06f, 0.06f, 1.1f));
            }

            for (float s = s0 + 1.25f; s < s1; s += 5f)
            {
                g[m.Dark].Beam(w.At(s, 0.1f, y - 1.6f), w.At(s, edge, y - 0.1f), 0.12f);
            }
        }

        /// <summary>A telescopic door of eight leaves, staggered in two planes, with horizontal stiffeners.</summary>
        static void BuildDoor(Group g, WallFrame w, Materials m, float half, float height)
        {
            const int leaves = 8;
            float leaf = half * 2f / leaves;
            for (int i = 0; i < leaves; i++)
            {
                float s = -half + leaf * (i + 0.5f);
                float depth = i % 2 == 0 ? -0.3f : -1.3f;
                g[m.Door, HallTextures.CladdingTileMetres].Box(w.At(s, depth, height * 0.5f), w.Size(leaf + 0.3f, 0.6f, height));
                for (float y = 4f; y < height; y += 6f)
                {
                    g[m.Steel].Box(w.At(s, depth + 0.4f, y), w.Size(leaf - 0.2f, 0.2f, 0.3f));
                }

                g[m.Paint].Box(w.At(s, depth + 0.31f, 0.6f), w.Size(leaf - 0.1f, 0.02f, 1.2f));
            }
        }

        static (GameObject roof, GameObject bay) BuildRoof(Transform root, AssemblyHallSettings hall, Materials m)
        {
            float h = hall.HalfWidth, c = hall.ClearHeight;
            const float bayHalf = 15f;
            var roof = new Group("Roof");
            var bay = new Group("Roof Bay");

            // The deck in four slabs around the central bay, and the bay's own slab.
            HallMeshBuilder deck = roof[m.Roof, HallTextures.CladdingTileMetres];
            float deckY = c + 6.5f;
            deck.Box(new Vector3(0f, deckY, (h + bayHalf) * 0.5f), new Vector3(2f * h + 1.2f, 1f, h - bayHalf + 0.6f));
            deck.Box(new Vector3(0f, deckY, -(h + bayHalf) * 0.5f), new Vector3(2f * h + 1.2f, 1f, h - bayHalf + 0.6f));
            deck.Box(new Vector3((h + bayHalf) * 0.5f, deckY, 0f), new Vector3(h - bayHalf + 0.6f, 1f, 2f * bayHalf));
            deck.Box(new Vector3(-(h + bayHalf) * 0.5f, deckY, 0f), new Vector3(h - bayHalf + 0.6f, 1f, 2f * bayHalf));
            bay[m.Roof, HallTextures.CladdingTileMetres].Box(new Vector3(0f, deckY, 0f), new Vector3(2f * bayHalf, 1f, 2f * bayHalf));

            // Trusses across the hall every 10 m with a light strip under each; the bay's share of the middle three goes with the bay.
            for (float z = -h + 5f; z <= h - 5f + 0.01f; z += 10f)
            {
                if (Mathf.Abs(z) < bayHalf)
                {
                    Truss(roof, m, -h, -bayHalf, z, c);
                    Truss(bay, m, -bayHalf, bayHalf, z, c);
                    Truss(roof, m, bayHalf, h, z, c);
                }
                else
                {
                    Truss(roof, m, -h, h, z, c);
                }
            }

            // Purlins along Z between the trusses.
            for (float x = -h + 5f; x <= h - 5f + 0.01f; x += 10f)
            {
                roof[m.Dark].Box(new Vector3(x, c + 5.8f, 0f), new Vector3(0.4f, 0.4f, 2f * h));
            }

            BuildCrane(roof, hall, m);
            return (roof.Write(root), bay.Write(root));
        }

        /// <summary>A Warren truss along X from <paramref name="x0"/> to <paramref name="x1"/> at <paramref name="z"/>, its bottom chord at the clear height.</summary>
        static void Truss(Group g, Materials m, float x0, float x1, float z, float c)
        {
            const float depth = 5.5f, panel = 5f;
            HallMeshBuilder steel = g[m.Steel];
            steel.Box(new Vector3((x0 + x1) * 0.5f, c + 0.4f, z), new Vector3(x1 - x0, 0.8f, 0.7f));
            steel.Box(new Vector3((x0 + x1) * 0.5f, c + depth, z), new Vector3(x1 - x0, 0.8f, 0.7f));
            bool up = true;
            for (float x = x0; x < x1 - 0.01f; x += panel)
            {
                float next = Mathf.Min(x + panel, x1);
                steel.Beam(new Vector3(x, c + 0.4f, z), new Vector3(x, c + depth, z), 0.35f);
                steel.Beam(new Vector3(x, up ? c + 0.4f : c + depth, z), new Vector3(next, up ? c + depth : c + 0.4f, z), 0.3f);
                up = !up;
            }

            g[m.LightStrip].Box(new Vector3((x0 + x1) * 0.5f, c - 0.2f, z), new Vector3(Mathf.Max(0.5f, x1 - x0 - 4f), 0.25f, 0.6f));
            g[m.Dark].Box(new Vector3((x0 + x1) * 0.5f, c + 0.05f, z), new Vector3(Mathf.Max(0.5f, x1 - x0 - 3.6f), 0.3f, 0.9f));
        }

        /// <summary>A bridge crane on the ±X rails: twin girders, end trucks, a trolley and a hook block on its cables.</summary>
        static void BuildCrane(Group g, AssemblyHallSettings hall, Materials m)
        {
            float h = hall.HalfWidth, y = hall.ClearHeight - 9.5f, z = -16f, span = h - 2f;
            g[m.Crane].Box(new Vector3(0f, y, z - 1.8f), new Vector3(span * 2f, 2.6f, 1.0f));
            g[m.Crane].Box(new Vector3(0f, y, z + 1.8f), new Vector3(span * 2f, 2.6f, 1.0f));
            g[m.Crane].Box(new Vector3(span - 0.5f, y - 0.6f, z), new Vector3(2.0f, 1.8f, 8f));
            g[m.Crane].Box(new Vector3(-span + 0.5f, y - 0.6f, z), new Vector3(2.0f, 1.8f, 8f));
            const float trolleyX = 7f;
            g[m.Dark].Box(new Vector3(trolleyX, y + 2.0f, z), new Vector3(5f, 1.6f, 5.2f));
            float hook = 66f;
            g[m.Dark].Beam(new Vector3(trolleyX - 0.4f, y - 1f, z), new Vector3(trolleyX - 0.4f, hook + 1.2f, z), 0.07f);
            g[m.Dark].Beam(new Vector3(trolleyX + 0.4f, y - 1f, z), new Vector3(trolleyX + 0.4f, hook + 1.2f, z), 0.07f);
            g[m.Crane].Box(new Vector3(trolleyX, hook, z), new Vector3(1.6f, 2.4f, 0.9f));
            g[m.Dark].Box(new Vector3(trolleyX, hook - 1.8f, z), new Vector3(0.35f, 1.2f, 0.35f));
        }

        /// <summary>Two access towers beside the stand with platforms and retracted catwalk arms reaching towards the stack.</summary>
        static void BuildGantries(Transform root, AssemblyHallSettings hall, Materials m)
        {
            var g = new Group("Gantries");
            const float height = 96f, half = 3f, level = 8f, armReach = 8.5f;
            foreach (float side in new[] { 1f, -1f })
            {
                var centre = new Vector3(side * 16f, 0f, -3f);
                Vector3[] corners =
                {
                    centre + new Vector3(half, 0f, half), centre + new Vector3(-half, 0f, half),
                    centre + new Vector3(-half, 0f, -half), centre + new Vector3(half, 0f, -half),
                };

                for (int i = 0; i < 4; i++)
                {
                    g[m.Steel].Box(corners[i] + Vector3.up * height * 0.5f, new Vector3(0.6f, height, 0.6f));
                    g[m.Dark].Box(corners[i] + Vector3.up * 0.3f, new Vector3(1.2f, 0.6f, 1.2f));
                }

                for (float y = level; y <= height + 0.01f; y += level)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 a = corners[i], b = corners[(i + 1) % 4];
                        g[m.Steel].Beam(a + Vector3.up * y, b + Vector3.up * y, 0.4f);
                        g[m.Steel].Beam(a + Vector3.up * (y - level), b + Vector3.up * y, 0.22f);
                        g[m.Steel].Beam(b + Vector3.up * (y - level), a + Vector3.up * y, 0.22f);
                    }

                    if (Mathf.Repeat(y, level * 2f) < 0.01f)
                    {
                        g[m.Grating].Box(centre + Vector3.up * (y + 0.05f), new Vector3(half * 2f, 0.1f, half * 2f));
                        // The arm: from the tower's inner face towards the stack, stopping clear of a 9 m stage.
                        float x0 = side * (16f - half), x1 = side * armReach;
                        var mid = new Vector3((x0 + x1) * 0.5f, y + 0.05f, centre.z);
                        float length = Mathf.Abs(x1 - x0);
                        g[m.Grating].Box(mid, new Vector3(length, 0.1f, 2.4f));
                        g[m.Dark].Box(mid - Vector3.up * 0.4f, new Vector3(length, 0.6f, 0.3f));
                        foreach (float dz in new[] { 1.2f, -1.2f })
                        {
                            g[m.Railing].Box(mid + new Vector3(0f, 1.1f, dz), new Vector3(length, 0.06f, 0.06f));
                            for (float t = 0f; t <= length + 0.01f; t += 2f)
                            {
                                g[m.Railing].Box(new Vector3(x0 - side * t, y + 0.6f, centre.z + dz), new Vector3(0.06f, 1.1f, 0.06f));
                            }
                        }

                        g[m.Railing].Box(new Vector3(x1, y + 1.1f, centre.z), new Vector3(0.06f, 0.06f, 2.4f));
                    }
                }
            }

            g.Write(root);
        }

        static void BuildLights(Transform root, AssemblyHallSettings hall)
        {
            var lights = new GameObject("Lights");
            lights.transform.SetParent(root, false);
            float h = hall.HalfWidth, c = hall.ClearHeight;

            // One rectangle light under each truss's light strip, facing down.
            for (float z = -h + 5f; z <= h - 5f + 0.01f; z += 10f)
            {
                Light light = NewLight(lights.transform, $"Strip {z:0}", LightType.Rectangle);
                light.transform.SetPositionAndRotation(new Vector3(0f, c - 0.5f, z), Quaternion.Euler(90f, 0f, 0f));
                // Stopped 12 m short of each wall: its grazing light on the cladding beside the strips blew out.
                light.areaSize = new Vector2(2f * h - 24f, 0.6f);
                light.lightUnit = LightUnit.Lumen;
                light.intensity = 2.6e6f;
                light.colorTemperature = 4800f;
                light.range = 260f;
            }

            // Floodlights on the walls, aimed at the stack: they model its round sides, which the roof light only grazes.
            (Vector3 position, bool shadows)[] floods =
            {
                (new Vector3(h - 3f, 45f, h - 3f), true), (new Vector3(-(h - 3f), 45f, h - 3f), false),
                (new Vector3(h - 3f, 75f, -(h - 3f)), false), (new Vector3(-(h - 3f), 30f, -(h - 3f)), true),
                (new Vector3(h - 3f, 14f, 0f), false), (new Vector3(0f, 14f, h - 3f), false),
            };
            foreach ((Vector3 position, bool shadows) in floods)
            {
                Light light = NewLight(lights.transform, "Flood", LightType.Spot);
                light.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(0f, 28f, 0f) - position));
                light.spotAngle = 75f;
                light.innerSpotAngle = 40f;
                light.lightUnit = LightUnit.Candela;
                light.intensity = 3.2e5f;
                light.colorTemperature = 5200f;
                light.range = 160f;
                light.GetComponent<HDAdditionalLightData>().EnableShadows(shadows);
            }
        }

        /// <summary>
        /// What the open roof bay lets in (off until the bay opens): a sky dome far beyond the hall (unlit, emissive, a
        /// gradient from haze to zenith) and daylight — a dimmed sun high to one side, with shadows, on the stack above the roof
        /// and the apron, and a cooler sky fill spot from the other side on the stack between the roof and 170 m. The hall's
        /// exposure stays fixed; these are sized to read at it.
        /// </summary>
        static GameObject BuildOpenSky(Transform root, AssemblyHallSettings hall)
        {
            var openSky = new GameObject("Open Sky");
            openSky.transform.SetParent(root, false);
            float c = hall.ClearHeight;
            var aim = new Vector3(0f, c + 30f, 0f);

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Sky Dome";
            Object.DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(openSky.transform, false);
            dome.transform.localScale = Vector3.one * 4000f;
            var renderer = dome.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = SkyDome();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The sun, low enough to model the stack's round sides; dimmed to what reads at the hall's fixed exposure. The roof
            // deck and walls shadow the interior, so inside it reaches only what the open bay lets it.
            Light key = NewLight(openSky.transform, "Daylight Key", LightType.Directional);
            key.transform.rotation = Quaternion.LookRotation(new Vector3(95f, -140f, -75f));
            key.lightUnit = LightUnit.Lux;
            key.intensity = 4000f;
            key.colorTemperature = 5600f;
            key.GetComponent<HDAdditionalLightData>().EnableShadows(true);

            Light fill = NewLight(openSky.transform, "Sky Fill", LightType.Spot);
            Vector3 fillPosition = new Vector3(110f, c + 40f, -90f);
            fill.transform.SetPositionAndRotation(fillPosition, Quaternion.LookRotation(aim - fillPosition));
            fill.spotAngle = 45f;
            fill.innerSpotAngle = 30f;
            fill.lightUnit = LightUnit.Candela;
            fill.intensity = 4e7f;
            fill.colorTemperature = 9000f;
            fill.range = 400f;

            openSky.SetActive(false);
            return openSky;
        }

        /// <summary>The sky dome's material: unlit, seen from inside (double-sided), emitting the sky gradient at daylight-sky luminance.</summary>
        static Material SkyDome()
        {
            Material material = LoadOrCreateMaterial("HallSkyDome", "HDRP/Unlit");
            material.SetColor("_UnlitColor", Color.black);
            material.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.SetUseEmissiveIntensity(material, true);
            HDMaterial.SetEmissiveColor(material, Color.white);
            HDMaterial.SetEmissiveIntensity(material, 1800f, EmissiveIntensityUnit.Nits);
            material.SetTexture("_EmissiveColorMap", HallTextures.SkyGradient(Art + "HallSky.png"));
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Light NewLight(Transform parent, string name, LightType type)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light>();
            light.type = type;
            var data = go.AddComponent<HDAdditionalLightData>();
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
            light.type = type;
            light.useColorTemperature = true;
            data.EnableShadows(false);
            return light;
        }
    }
}
