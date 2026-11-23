using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Sites;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The launch site's surroundings (Sprint 6 T2), generated:
    /// <list type="bullet">
    /// <item>the ground patch (<c>Facilities/site_ground</c>, a site piece): four nested square rings of a regular grid (3 m spacing
    /// within 360 m of the pad, 12, 48 and 192 m out to 23 km), the natural ground's heights baked in (a low sandy coastal plain with
    /// shallow swales, the foredune ridge, the beach shelving under the sea at the site's coast; the crawlerway on its raised bed), each
    /// ring's border stitched to the coarser ring's edge; Spatium/Terrain/Ground with the site map (asphalt and crawlerway distances, scrub
    /// density, mown clearings) from <c>tools/blender/parts/site_layout.json</c>, the one home of the site's layout;</item>
    /// <item>the deluge's steam cloud (<c>FX/LaunchCloud</c>, a <see cref="LaunchCloudView"/>): the trench's billows and the mount's boil;</item>
    /// <item>the floodlights' beam cone and material (Spatium/FX/Beam);</item>
    /// <item>the launch look's tunables (<see cref="LaunchLookSettings"/>).</item>
    /// </list>
    /// Runs inside the art import (after the facilities, before the facility library lists the site's pieces). Rewritten each run.
    /// </summary>
    public static class LaunchSiteContentBuilder
    {
        public const string GroundAddress = "Facilities/site_ground";
        public const string CloudAddress = "FX/LaunchCloud";
        public const string SettingsPath = "Assets/_Project/ScriptableObjects/Config/LaunchLookSettings.asset";
        const string Folder = "Assets/_Project/Art/Terrain/Site";
        const string GroundPrefabPath = "Assets/_Project/Prefabs/Facilities/site_ground.prefab";
        const string CloudPrefabPath = "Assets/_Project/Prefabs/FX/LaunchCloud.prefab";
        const string LayoutPath = "tools/blender/parts/site_layout.json";
        const string BeamMaterialPath = "Assets/_Project/Art/FX/FloodBeam.mat";

        /// <summary>The site map's half extent, m, and its size, texels (5.9 m a texel; its distances stay sharp between texels).</summary>
        const float MapExtent = 6000f;
        const int MapSize = 2048;

        /// <summary>The rings: half size and grid spacing, m (each ring's spacing divides the next's; the apron's half sizes, 60 and 150 m, are multiples of 3).</summary>
        static readonly (float half, float spacing)[] Rings = { (360f, 3f), (1440f, 12f), (5760f, 48f), (23040f, 192f) };

        /// <summary>The asphalt roads' and the crawlerway's distances are stored to this range, m.</summary>
        const float AsphaltRange = 32f, CrawlerRange = 64f;

        sealed class Segment
        {
            public Vector2 A, B;
            public bool Crawler;
        }

        sealed class Layout
        {
            public readonly List<Segment> Roads = new List<Segment>();
            public readonly List<Vector3> Clearings = new List<Vector3>();   // x, y, radius
            public float CoastRoadInland;
        }

        [MenuItem("Spatium/Content/Build launch site")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            var universe = AssetDatabase.LoadAssetAtPath<UniverseAsset>(UniverseContentBuilder.UniversePath)
                ?? throw new InvalidOperationException("The universe is missing: run the universe builder first.");
            float coastOffset = (float)universe.CoastOffsetEast;
            float planetRadius = (float)universe.LaunchBody.Radius;
            Layout layout = ReadLayout(coastOffset);

            Texture2D map = BuildMap(layout, coastOffset);
            Material ground = GroundMaterial(map, planetRadius);
            BuildGroundPrefab(layout, coastOffset, ground);
            BuildCloudPrefab();
            BeamMaterial();

            var settings = ContentUtil.LoadOrCreateSettings<LaunchLookSettings>(SettingsPath);
            // The plume's core luminance the camera meters on is the sea-level plume material's (ArtImportBuilder writes it on the views).
            settings.EditorAuthor(CloudAddress, ArtImportBuilder.SeaLevelPlumeLuminance);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        // ---- the layout ------------------------------------------------------------------------------------------------------------

        static Layout ReadLayout(float coastOffset)
        {
            JObject json = JObject.Parse(File.ReadAllText(LayoutPath));
            var layout = new Layout { CoastRoadInland = json.Value<float>("coast_road_inland_m") };
            foreach (JToken road in json["roads"]!)
            {
                bool crawler = road.Value<string>("kind") == "crawler";
                var points = new List<Vector2>();
                foreach (JToken p in road["points"]!)
                {
                    points.Add(new Vector2(p[0]!.Value<float>(), p[1]!.Value<float>()));
                }

                if (road.Value<bool?>("loop") == true)
                {
                    points.Add(points[0]);
                }

                for (int i = 0; i + 1 < points.Count; i++)
                {
                    layout.Roads.Add(new Segment { A = points[i], B = points[i + 1], Crawler = crawler });
                }
            }

            // The coast road: inland of the dunes, following the coast's line the whole length of the map.
            Vector2 previous = Vector2.zero;
            for (float y = -MapExtent - 200f; y <= MapExtent + 200f; y += 100f)
            {
                var point = new Vector2(CoastLine(y, coastOffset) - layout.CoastRoadInland, y);
                if (y > -MapExtent - 200f)
                {
                    layout.Roads.Add(new Segment { A = previous, B = point, Crawler = false });
                }

                previous = point;
            }

            foreach (JToken clearing in json["clearings"]!)
            {
                JToken at = clearing["at"]!;
                layout.Clearings.Add(new Vector3(at[0]!.Value<float>(), at[1]!.Value<float>(), clearing.Value<float>("radius")));
            }

            return layout;
        }

        /// <summary>The site's coast line, metres east of the site at <paramref name="north"/> metres north: SiteCoast.hlsl's SpatiumCoastLine (keep in step).</summary>
        static float CoastLine(float north, float coastOffset) =>
            coastOffset + 260f * Mathf.Sin(north / 1700f) + 120f * Mathf.Sin(north / 530f + 1.3f) + 40f * Mathf.Sin(north / 170f + 0.7f);

        // ---- the natural ground ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The natural ground's height above sea level at (x east, y north), m: a low sandy plain (+1.5 to +3 m) with shallow swales, the
        /// foredune's ridge (to +6 m) behind the beach, the beach shelving into the sea past the coast line, the crawlerway on its bed.
        /// </summary>
        static float NaturalHeight(float x, float y, float coastOffset, Layout layout)
        {
            float seaward = x - CoastLine(y, coastOffset);
            float plain = 2.1f + 0.9f * (Noise(x / 640f, y / 640f, 3) - 0.5f) * 2f + 0.35f * (Noise(x / 170f, y / 170f, 7) - 0.5f) * 2f;
            // Swales: wet low ground in the plain's hollows.
            float swale = Mathf.Clamp01((0.38f - Noise(x / 1100f, y / 1100f, 11)) * 4f);
            plain -= swale * 1.3f;
            // The foredune: a ridge some 110 m inland of the coast, its crest wandering.
            float duneCentre = -110f + 25f * (Noise(0f, y / 300f, 17) - 0.5f) * 2f;
            float dune = (3.2f + 1.6f * Noise(x / 60f, y / 90f, 19)) * Mathf.Exp(-Mathf.Pow((seaward - duneCentre) / 42f, 2f));
            float inland = plain + dune;
            // The beach: +1.6 m at its back (60 m inland), sea level at the line, shelving at 3.5 % under the sea.
            float beach = seaward < 0f ? -seaward * (1.6f / 60f) : -seaward * 0.035f;
            beach = Mathf.Max(beach, -6f);
            float h = Mathf.Lerp(inland, beach, Smooth(-110f, -50f, seaward));
            if (seaward < -50f)
            {
                h = Mathf.Max(h, beach);
            }

            // The crawlerway's bed: 1.2 m above the plain, its shoulders 2:1.
            float crawler = DistanceTo(layout, new Vector2(x, y), true);
            h += 1.2f * Smooth(29f, 23f, crawler) * (1f - Smooth(-200f, -100f, seaward));
            return h;
        }

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float DistanceTo(Layout layout, Vector2 p, bool crawler)
        {
            float best = float.MaxValue;
            for (int i = 0; i < layout.Roads.Count; i++)
            {
                Segment s = layout.Roads[i];
                if (s.Crawler != crawler)
                {
                    continue;
                }

                best = Mathf.Min(best, SegmentDistance(p, s.A, s.B));
            }

            return best;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>Seeded value noise in [0, 1] (smooth, a lattice of hashed values).</summary>
        static float Noise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 1597334677u ^ (uint)y * 3812015801u ^ (uint)seed * 2654435761u;
                h ^= h >> 16;
                h *= 0x7feb352du;
                h ^= h >> 15;
                h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        // ---- the site map ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// RGBA, linear, uncompressed (its distances must not be quantised further): R the distance to the nearest asphalt road's centre
        /// line over 32 m, G to the crawlerway's over 64 m, B the scrub's density, A the mown clearings.
        /// </summary>
        static Texture2D BuildMap(Layout layout, float coastOffset)
        {
            string path = $"{Folder}/SiteMap.png";
            var pixels = new Color32[MapSize * MapSize];
            float texel = 2f * MapExtent / MapSize;
            var asphalt = new List<Segment>();
            var crawler = new List<Segment>();
            foreach (Segment s in layout.Roads)
            {
                (s.Crawler ? crawler : asphalt).Add(s);
            }

            for (int j = 0; j < MapSize; j++)
            {
                float y = -MapExtent + (j + 0.5f) * texel;
                for (int i = 0; i < MapSize; i++)
                {
                    float x = -MapExtent + (i + 0.5f) * texel;
                    var p = new Vector2(x, y);
                    float dA = Nearest(asphalt, p, AsphaltRange);
                    float dC = Nearest(crawler, p, CrawlerRange);
                    float scrub = 0.35f + 0.75f * Noise(x / 380f, y / 380f, 23) + 0.25f * (Noise(x / 90f, y / 90f, 29) - 0.5f);
                    float clearing = 0f;
                    for (int k = 0; k < layout.Clearings.Count; k++)
                    {
                        Vector3 c = layout.Clearings[k];
                        float d = new Vector2(x - c.x, y - c.y).magnitude;
                        // Ragged edges: the mowing follows the scrub, not a circle.
                        float edge = c.z + 30f * (Noise(x / 45f, y / 45f, 31) - 0.5f);
                        clearing = Mathf.Max(clearing, Mathf.Clamp01((edge - d) / 25f));
                    }

                    pixels[j * MapSize + i] = new Color32(Byte(dA / AsphaltRange), Byte(dC / CrawlerRange), Byte(Mathf.Clamp01(scrub)), Byte(clearing));
                }
            }

            var texture = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = MapSize;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Nearest(List<Segment> segments, Vector2 p, float range)
        {
            float best = range;
            for (int i = 0; i < segments.Count; i++)
            {
                Segment s = segments[i];
                // Cheap rejection: the segment's box grown by the range.
                if (p.x < Mathf.Min(s.A.x, s.B.x) - best || p.x > Mathf.Max(s.A.x, s.B.x) + best
                    || p.y < Mathf.Min(s.A.y, s.B.y) - best || p.y > Mathf.Max(s.A.y, s.B.y) + best)
                {
                    continue;
                }

                best = Mathf.Min(best, SegmentDistance(p, s.A, s.B));
            }

            return best;
        }

        static byte Byte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);

        // ---- the ground's material and rings -----------------------------------------------------------------------------------------

        static Material GroundMaterial(Texture2D map, float planetRadius)
        {
            string path = $"{Folder}/SiteGround.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Spatium/Terrain/Ground"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find("Spatium/Terrain/Ground");
            material.SetTexture("_GroundSiteMap", map);
            material.SetFloat("_GroundMapExtent", MapExtent);
            material.SetFloat("_GroundPlanetRadius", planetRadius);
            material.SetVector("_GroundPadBlend", new Vector4(15f, 600f, 0f, 0f));
            material.SetVector("_GroundFar", new Vector4(15000f, 22500f, 0f, 0f));
            // Linear albedos (a material's colour is stored sRGB and linearised on upload): Florida's coastal sand, sea oats, saw
            // palmetto scrub, mown bahia grass, asphalt, river rock, scorch, shallow water.
            material.SetColor("_GroundSand", new Color(0.50f, 0.45f, 0.35f, 1f).gamma);
            material.SetColor("_GroundDune", new Color(0.26f, 0.24f, 0.13f, 1f).gamma);
            material.SetColor("_GroundScrub", new Color(0.050f, 0.068f, 0.030f, 1f).gamma);
            material.SetColor("_GroundGrass", new Color(0.080f, 0.115f, 0.040f, 1f).gamma);
            material.SetColor("_GroundRoad", new Color(0.075f, 0.075f, 0.072f, 1f).gamma);
            material.SetColor("_GroundRock", new Color(0.33f, 0.30f, 0.25f, 1f).gamma);
            material.SetColor("_GroundBurn", new Color(0.045f, 0.040f, 0.035f, 1f).gamma);
            material.SetColor("_GroundSea", new Color(0.012f, 0.040f, 0.050f, 1f).gamma);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void BuildGroundPrefab(Layout layout, float coastOffset, Material material)
        {
            var root = new GameObject("site_ground");
            try
            {
                var renderers = new List<Renderer>();
                for (int k = 0; k < Rings.Length; k++)
                {
                    Mesh mesh = RingMesh(k, layout, coastOffset);
                    var ring = new GameObject($"Ring{k}");
                    ring.transform.SetParent(root.transform, false);
                    ring.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = ring.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    // Gentle relief: it receives the Sun's shadows, it casts none worth their cost.
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = true;
                    renderers.Add(renderer);
                }

                var view = root.AddComponent<SiteGroundView>();
                ContentUtil.WriteList(view, "_rings", renderers.ToArray());
                Directory.CreateDirectory(Path.GetDirectoryName(GroundPrefabPath)!);
                ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, GroundPrefabPath), GroundAddress);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Ring <paramref name="k"/>: a grid at the ring's spacing over its square, without the cells the finer ring covers; its outer
        /// border's heights are the coarser ring's edge, linearly between that ring's vertices (no cracks where the two meet). Heights are
        /// the natural ground's (GroundShape.hlsl fits the pad set's apron and the planet's curvature in the vertex stage).
        /// </summary>
        static Mesh RingMesh(int k, Layout layout, float coastOffset)
        {
            (float half, float spacing) = Rings[k];
            float inner = k > 0 ? Rings[k - 1].half : -1f;
            float coarse = k + 1 < Rings.Length ? Rings[k + 1].spacing : spacing;
            int n = Mathf.RoundToInt(2f * half / spacing) + 1;
            var vertices = new Vector3[n * n];
            var normals = new Vector3[n * n];
            for (int j = 0; j < n; j++)
            {
                float y = -half + j * spacing;
                for (int i = 0; i < n; i++)
                {
                    float x = -half + i * spacing;
                    float h = BorderHeight(x, y, half, coarse, coastOffset, layout);
                    vertices[j * n + i] = new Vector3(x, h, y);
                    float e = spacing;
                    float dx = NaturalHeight(x + e, y, coastOffset, layout) - NaturalHeight(x - e, y, coastOffset, layout);
                    float dy = NaturalHeight(x, y + e, coastOffset, layout) - NaturalHeight(x, y - e, coastOffset, layout);
                    normals[j * n + i] = new Vector3(-dx / (2f * e), 1f, -dy / (2f * e)).normalized;
                }
            }

            var triangles = new List<int>((n - 1) * (n - 1) * 6);
            for (int j = 0; j + 1 < n; j++)
            {
                for (int i = 0; i + 1 < n; i++)
                {
                    float cx = -half + (i + 0.5f) * spacing, cy = -half + (j + 0.5f) * spacing;
                    if (Mathf.Abs(cx) < inner && Mathf.Abs(cy) < inner)
                    {
                        continue;
                    }

                    // Well out to sea the patch stops: the near ocean and the sky planet's sea carry on from its shallows.
                    if (cx - CoastLine(cy, coastOffset) > 260f + spacing)
                    {
                        continue;
                    }

                    int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }

            string path = $"{Folder}/SiteGround_Ring{k}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created)
            {
                mesh = new Mesh { name = $"SiteGround_Ring{k}" };
            }

            mesh.Clear();
            mesh.indexFormat = n * n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.SetTriangles(triangles, 0);
            // The vertex stage moves the ground: down by the curvature (42 m at the rim), into a pad set's trench, up or down to its apron.
            mesh.bounds = new Bounds(new Vector3(0f, -25f, 0f), new Vector3(2f * half, 110f, 2f * half));
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }

            return mesh;
        }

        /// <summary>The natural height, except on the ring's outer border: there the coarser ring's edge, linear between its vertices.</summary>
        static float BorderHeight(float x, float y, float half, float coarse, float coastOffset, Layout layout)
        {
            bool onX = Mathf.Abs(Mathf.Abs(x) - half) < 1e-3f, onY = Mathf.Abs(Mathf.Abs(y) - half) < 1e-3f;
            if (!onX && !onY)
            {
                return NaturalHeight(x, y, coastOffset, layout);
            }

            // Along the border the free coordinate runs between coarse vertices.
            float along = onX ? y : x;
            float a = Mathf.Floor((along + half) / coarse) * coarse - half;
            float b = a + coarse;
            float t = (along - a) / coarse;
            float ha = onX ? NaturalHeight(x, a, coastOffset, layout) : NaturalHeight(a, y, coastOffset, layout);
            float hb = onX ? NaturalHeight(x, b, coastOffset, layout) : NaturalHeight(b, y, coastOffset, layout);
            return Mathf.Lerp(ha, hb, t);
        }

        // ---- the deluge cloud --------------------------------------------------------------------------------------------------------

        static void BuildCloudPrefab()
        {
            Material material = ArtImportBuilder.SmokeMaterial(ArtImportBuilder.SmokeMaterialPath, 0.65f, 0.45f);
            var root = new GameObject("LaunchCloud");
            try
            {
                // The trench's mouth: billows driven east along the ground, rolling, swelling, rising slowly as they cool.
                ParticleSystem trench = Emitter(root.transform, "Trench", material, 10000,
                    lifetime: new ParticleSystem.MinMaxCurve(26f, 46f), speed: new ParticleSystem.MinMaxCurve(18f, 42f),
                    size: new ParticleSystem.MinMaxCurve(22f, 36f), buoyancy: -0.02f, grow: 7f);
                ParticleSystem.ShapeModule trenchShape = trench.shape;
                trenchShape.shapeType = ParticleSystemShapeType.Box;
                trenchShape.scale = new Vector3(18f, 6f, 2f);
                // Out along +x (the trench runs east), fanning a little and lifting off the ground.
                trenchShape.rotation = new Vector3(0f, 90f, 0f);
                trenchShape.randomDirectionAmount = 0.35f;

                // The mount: steam bursting up and out round the table as the deluge meets the exhaust.
                ParticleSystem mount = Emitter(root.transform, "Mount", material, 4000,
                    lifetime: new ParticleSystem.MinMaxCurve(18f, 34f), speed: new ParticleSystem.MinMaxCurve(10f, 26f),
                    size: new ParticleSystem.MinMaxCurve(18f, 30f), buoyancy: -0.03f, grow: 6f);
                ParticleSystem.ShapeModule ring = mount.shape;
                ring.shapeType = ParticleSystemShapeType.Circle;
                ring.radius = 12f;
                ring.radiusThickness = 0.2f;
                // The circle lies in the XY plane of the emitter: turned to lie flat, its particles leave outward and upward.
                ring.rotation = new Vector3(-90f, 0f, 0f);
                ring.randomDirectionAmount = 0.25f;
                ParticleSystem.VelocityOverLifetimeModule up = mount.velocityOverLifetime;
                up.y = new ParticleSystem.MinMaxCurve(4f);

                var view = root.AddComponent<LaunchCloudView>();
                ContentUtil.Write(view, ("_trench", trench), ("_mount", mount));
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_fullRates").vector2Value = new Vector2(260f, 110f);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Directory.CreateDirectory(Path.GetDirectoryName(CloudPrefabPath)!);
                ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, CloudPrefabPath), CloudAddress);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static ParticleSystem Emitter(Transform parent, string name, Material material, int max, ParticleSystem.MinMaxCurve lifetime,
            ParticleSystem.MinMaxCurve speed, ParticleSystem.MinMaxCurve size, float buoyancy, float grow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            // In the site's own space: the cloud stays on the ground through the floating origin's moves.
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = max;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = buoyancy;
            // rgb: steam's albedo tint (near white, a little exhaust grey), a: its opacity.
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.96f, 0.95f, 0.93f, 0.6f), new Color(0.86f, 0.85f, 0.83f, 0.45f));

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLife = particles.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.15f, 1.4f),
                new Keyframe(1f, grow)));

            // Drag: the jet slows quickly in the air, the billows then roll on slowly.
            ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.12f;
            drag.limit = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 40f), new Keyframe(0.25f, 6f), new Keyframe(1f, 2f)));

            // The wind (LaunchCloudView.SetWind), in the site's axes.
            ParticleSystem.VelocityOverLifetimeModule wind = particles.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.Local;
            wind.x = new ParticleSystem.MinMaxCurve(0f);
            wind.y = new ParticleSystem.MinMaxCurve(0f);
            wind.z = new ParticleSystem.MinMaxCurve(0f);

            ParticleSystem.ColorOverLifetimeModule colour = particles.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.03f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            ParticleSystem.RotationOverLifetimeModule rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);

            ParticleSystem.TextureSheetAnimationModule sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.999f);
            sheet.cycleCount = 1;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            return particles;
        }

        // ---- the floodlights' beams --------------------------------------------------------------------------------------------------

        /// <summary>The beam shader's bounding cone: apex at the lamp, along +Z, the beam's full angle and length (shared by every beam).</summary>
        internal static Mesh BeamMesh(float fullAngleDegrees, float length)
        {
            string path = $"Assets/_Project/Art/FX/FloodBeam_{Mathf.RoundToInt(fullAngleDegrees)}_{Mathf.RoundToInt(length)}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            const int segments = 20, rings = 8;
            float tan = Mathf.Tan(0.5f * fullAngleDegrees * Mathf.Deg2Rad) * 1.25f;
            var vertices = new List<Vector3> { Vector3.zero };
            var triangles = new List<int>();
            for (int r = 1; r <= rings; r++)
            {
                float z = length * Mathf.Pow(r / (float)rings, 1.5f);
                for (int s = 0; s < segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * z * tan + Mathf.Cos(a) * 0.8f, Mathf.Sin(a) * z * tan + Mathf.Sin(a) * 0.8f, z));
                }
            }

            for (int s = 0; s < segments; s++)
            {
                triangles.Add(0); triangles.Add(1 + (s + 1) % segments); triangles.Add(1 + s);
            }

            for (int r = 1; r < rings; r++)
            {
                int a0 = 1 + (r - 1) * segments, b0 = 1 + r * segments;
                for (int s = 0; s < segments; s++)
                {
                    int s1 = (s + 1) % segments;
                    triangles.Add(a0 + s); triangles.Add(a0 + s1); triangles.Add(b0 + s);
                    triangles.Add(a0 + s1); triangles.Add(b0 + s1); triangles.Add(b0 + s);
                }
            }

            int last = 1 + (rings - 1) * segments;
            int cap = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, length));
            for (int s = 0; s < segments; s++)
            {
                triangles.Add(cap); triangles.Add(last + s); triangles.Add(last + (s + 1) % segments);
            }

            mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        internal static Material BeamMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(BeamMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Spatium/FX/Beam"));
                AssetDatabase.CreateAsset(material, BeamMaterialPath);
            }

            // Humid coastal air at night: a scattering coefficient of ~1.5e-4 per metre (visibility ~25 km), aerosol forward scatter.
            material.SetFloat("_Scattering", 1.5e-4f);
            material.SetFloat("_Forward", 0.72f);
            material.SetFloat("_HalfAngle", 0.5f * ArtImportBuilder.FloodBeamAngle);
            material.SetFloat("_Length", ArtImportBuilder.FloodBeamLength);
            material.SetFloat("_LampRadius", 0.7f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
