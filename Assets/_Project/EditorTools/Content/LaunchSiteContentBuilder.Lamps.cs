using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using Spatium.Gameplay.Sites;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The site's night lamps (S6 T10): one mesh of point lamps (Spatium/FX/Lamp) in the site frame from the layout — the aviation
    /// obstruction lights (steady red, FAA L-810 ≈ 32.5 cd on the towers' sides, brighter beacons on their tops), sodium road lamps along
    /// the asphalt roads (≈ 9 m up, ≈ 6,000 cd toward the road, seen from afar as an orange string), the assembly building's and control
    /// centre's door and window lights — and six spot lights pooling on the ground round the flood masts. A <see cref="SiteLampsView"/>
    /// on the root; the night lights' level is the floodlights'.
    /// </summary>
    public static partial class LaunchSiteContentBuilder
    {
        public const string LampsAddress = "Facilities/site_lamps";
        const string LampsPrefabPath = "Assets/_Project/Prefabs/Facilities/site_lamps.prefab";
        const string LampMaterialPath = "Assets/_Project/Art/FX/SiteLamp.mat";
        const string LampMeshPath = Folder + "/SiteLamps.asset";

        static readonly Color ObstructionRed = new Color(1f, 0.06f, 0.02f);
        static readonly Color Sodium = new Color(1f, 0.55f, 0.18f);
        static readonly Color WarmWhite = new Color(1f, 0.82f, 0.62f);

        sealed class Lamps
        {
            public readonly List<Vector3> Positions = new List<Vector3>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<Vector2> Corners = new List<Vector2>();
            public readonly List<Vector4> Data = new List<Vector4>();
            public readonly List<int> Indices = new List<int>();

            public void Add(Vector3 position, Color colour, float candela, float size)
            {
                int start = Positions.Count;
                Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                for (int i = 0; i < 4; i++)
                {
                    Positions.Add(position);
                    Colours.Add(colour);
                    Corners.Add(corners[i]);
                    Data.Add(new Vector4(candela, size, 0f, 0f));
                }

                Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
                Indices.Add(start); Indices.Add(start + 2); Indices.Add(start + 3);
            }
        }

        static void BuildLamps(Layout layout, float coastOffset)
        {
            JObject json = JObject.Parse(File.ReadAllText(LayoutPath));
            var lamps = new Lamps();

            // The lightning towers: a beacon on top, steady reds at a third and two thirds of the height, on two faces.
            JToken towers = json["lightning_towers"]!;
            float towerHeight = towers.Value<float>("height");
            foreach (JToken p in towers["points"]!)
            {
                float x = p[0]!.Value<float>(), y = p[1]!.Value<float>();
                lamps.Add(new Vector3(x, towerHeight + 1.5f, y), ObstructionRed, 1500f, 0.5f);
                foreach (float f in new[] { 0.34f, 0.67f })
                {
                    float half = Mathf.Lerp(5.5f, 1.3f, f) + 0.4f;
                    lamps.Add(new Vector3(x + half, towerHeight * f, y), ObstructionRed, 32.5f, 0.3f);
                    lamps.Add(new Vector3(x - half, towerHeight * f, y), ObstructionRed, 32.5f, 0.3f);
                }
            }

            // The water tower's top and the flood masts' tops.
            JToken water = json["water_tower"]!;
            lamps.Add(new Vector3(water["at"]![0]!.Value<float>(), water.Value<float>("height") + 1f, water["at"]![1]!.Value<float>()), ObstructionRed, 200f, 0.4f);
            JToken masts = json["flood_masts"]!;
            float mastHeight = masts.Value<float>("height"), mastRadius = masts.Value<float>("radius");
            var mastFeet = new List<Vector3>();
            foreach (JToken a in masts["angles_deg"]!)
            {
                float angle = a.Value<float>() * Mathf.Deg2Rad;
                float x = Mathf.Cos(angle) * mastRadius, y = Mathf.Sin(angle) * mastRadius;
                lamps.Add(new Vector3(x, mastHeight + 1.2f, y), ObstructionRed, 32.5f, 0.3f);
                mastFeet.Add(new Vector3(x, NaturalHeight(x, y, coastOffset, layout), y));
            }

            // Sodium road lamps along the asphalt roads, every 55 m, on alternate sides.
            float carried = 0f;
            int side = 1;
            foreach (Segment road in layout.Roads)
            {
                if (road.Crawler)
                {
                    continue;
                }

                Vector2 along = road.B - road.A;
                float length = along.magnitude;
                if (length < 1f)
                {
                    continue;
                }

                Vector2 dir = along / length, across = new Vector2(-dir.y, dir.x);
                for (float s = 55f - carried; s < length; s += 55f)
                {
                    Vector2 at = road.A + dir * s + across * (5.5f * side);
                    side = -side;
                    if (Mathf.Abs(at.x) > MapExtent || Mathf.Abs(at.y) > MapExtent)
                    {
                        continue;
                    }

                    lamps.Add(new Vector3(at.x, NaturalHeight(at.x, at.y, coastOffset, layout) + 9f, at.y), Sodium, 6000f, 0.6f);
                }

                carried = (length - (55f - carried)) % 55f;
            }

            // The assembly building: red on its four roof corners, a row of warm lights over the door; the control centre's windows.
            AddBuildingLights(lamps, json["assembly"]!, true);
            AddBuildingLights(lamps, json["control_centre"]!, false);

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(LampMeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "SiteLamps" };
                AssetDatabase.CreateAsset(mesh, LampMeshPath);
            }

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(lamps.Positions);
            mesh.SetColors(lamps.Colours);
            mesh.SetUVs(0, lamps.Corners);
            mesh.SetUVs(1, lamps.Data);
            mesh.SetTriangles(lamps.Indices, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * MapExtent, 600f, 2f * MapExtent));
            EditorUtility.SetDirty(mesh);

            var material = AssetDatabase.LoadAssetAtPath<Material>(LampMaterialPath);
            if (material == null || material.shader.name != "Spatium/FX/Lamp")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(LampMaterialPath);
                }

                material = new Material(Shader.Find("Spatium/FX/Lamp"));
                AssetDatabase.CreateAsset(material, LampMaterialPath);
            }

            EditorUtility.SetDirty(material);

            var root = new GameObject("site_lamps");
            try
            {
                var lampsObject = new GameObject("Lamps");
                lampsObject.transform.SetParent(root.transform, false);
                lampsObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = lampsObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;

                // The ground lit round each flood mast: a wide spot from its head straight down (the lamps' spill and a work light).
                var pools = new List<Light>();
                var intensities = new List<float>();
                foreach (Vector3 foot in mastFeet)
                {
                    var poolObject = new GameObject("Pool");
                    poolObject.transform.SetParent(root.transform, false);
                    poolObject.transform.localPosition = foot + Vector3.up * (mastHeight - 2f);
                    poolObject.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    var light = poolObject.AddComponent<Light>();
                    light.type = LightType.Spot;
                    HDAdditionalLightData data = poolObject.AddComponent<HDAdditionalLightData>();
                    HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
                    light.type = LightType.Spot;
                    light.lightUnit = LightUnit.Candela;
                    light.spotAngle = 120f;
                    light.innerSpotAngle = 40f;
                    light.range = 160f;
                    light.color = WarmWhite;
                    light.intensity = 0f;
                    light.shadows = LightShadows.None;
                    light.enabled = false;
                    pools.Add(light);
                    // ≈ 15 lux at the mast's foot: a work-lit pool 60 m across.
                    intensities.Add(15f * mastHeight * mastHeight);
                }

                var view = root.AddComponent<SiteLampsView>();
                ContentUtil.Write(view, ("_lamps", renderer));
                ContentUtil.WriteList(view, "_pools", pools.ToArray());
                var serialized = new SerializedObject(view);
                SerializedProperty intensity = serialized.FindProperty("_poolIntensity");
                intensity.arraySize = intensities.Count;
                for (int i = 0; i < intensities.Count; i++)
                {
                    intensity.GetArrayElementAtIndex(i).floatValue = intensities[i];
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
                Directory.CreateDirectory(Path.GetDirectoryName(LampsPrefabPath)!);
                ArtImportBuilder.MakeAddressable(PrefabUtility.SaveAsPrefabAsset(root, LampsPrefabPath), LampsAddress);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>A building's lights from its layout entry (at, size [l, w, h], yaw): red on the roof's corners; for the big hall a row
        /// over its door, for an office rows of lit windows on its long faces.</summary>
        static void AddBuildingLights(Lamps lamps, JToken building, bool hall)
        {
            var at = new Vector2(building["at"]![0]!.Value<float>(), building["at"]![1]!.Value<float>());
            float length = building["size"]![0]!.Value<float>(), width = building["size"]![1]!.Value<float>(), height = building["size"]![2]!.Value<float>();
            float yaw = building.Value<float>("yaw_deg") * Mathf.Deg2Rad;
            var u = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
            var v = new Vector2(-u.y, u.x);
            Vector3 Local(float a, float b, float z)
            {
                Vector2 p = at + u * a + v * b;
                return new Vector3(p.x, z, p.y);
            }

            foreach (float a in new[] { -0.5f, 0.5f })
            {
                foreach (float b in new[] { -0.5f, 0.5f })
                {
                    lamps.Add(Local(a * length, b * width, height + 1f), ObstructionRed, hall ? 200f : 32.5f, 0.4f);
                }
            }

            if (hall)
            {
                for (int i = -4; i <= 4; i++)
                {
                    lamps.Add(Local(0.5f * length + 1f, i * 9f, 22f), WarmWhite, 2500f, 0.6f);
                }

                return;
            }

            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i < 14; i++)
                {
                    float a = (i + 0.5f) / 14f - 0.5f;
                    if (((i * 7 + row * 3) % 5) == 0)
                    {
                        continue;
                    }

                    lamps.Add(Local(a * length, 0.5f * width + 0.3f, 3f + row * 5f), WarmWhite, 120f, 1.2f);
                    lamps.Add(Local(a * length, -0.5f * width - 0.3f, 3f + row * 5f), WarmWhite, 120f, 1.2f);
                }
            }
        }
    }
}
