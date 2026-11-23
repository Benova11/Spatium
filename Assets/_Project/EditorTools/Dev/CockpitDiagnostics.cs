using System.IO;
using System.Text;
using Spatium.EditorTools.Content;
using Spatium.Gameplay.Cockpit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev only: checks the generated cockpit prefab against its host capsule without play mode. Logs, in the prefab root's space, every
    /// renderer's bounds and LOD, the eye and the display quads, and the capsule part prefab's bounds; renders the interior alone from
    /// the eye (a sun through the windows, floods on) to <c>Library/captures/cockpit_prefab/</c>.
    /// <c>tools/art/unity-run.sh Spatium.EditorTools.Dev.CockpitDiagnostics.Run</c>.
    /// </summary>
    public static class CockpitDiagnostics
    {
        public static void Run()
        {
            var log = new StringBuilder("CockpitDiagnostics:\n");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Interiors/cockpit_2m5.prefab");
            if (prefab == null)
            {
                Debug.LogError("CockpitDiagnostics: no cockpit prefab");
                return;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject interior = Object.Instantiate(prefab);
            var view = interior.GetComponent<CockpitInteriorView>();
            log.AppendLine($"eye {view.EyePosition} fwd {view.EyeRotation * Vector3.forward} up {view.EyeRotation * Vector3.up}");
            foreach (LODGroup group in interior.GetComponentsInChildren<LODGroup>(true))
            {
                log.AppendLine($"LODGroup on {group.name}: size {group.size} lods {group.lodCount}");
            }

            foreach (Renderer renderer in interior.GetComponentsInChildren<Renderer>(true))
            {
                Bounds b = renderer.bounds;
                string mats = string.Join(",", System.Array.ConvertAll(renderer.sharedMaterials, m => m != null ? m.name : "null"));
                log.AppendLine($"  {Path(renderer.transform)}: centre {b.center} size {b.size} enabled {renderer.enabled} active {renderer.gameObject.activeInHierarchy} shadows {renderer.shadowCastingMode} mats {mats}");
            }

            foreach (Light light in interior.GetComponentsInChildren<Light>(true))
            {
                log.AppendLine($"  light {light.name}: {light.type} at {light.transform.position} fwd {light.transform.forward} intensity {light.intensity} {light.lightUnit} enabled {light.enabled}");
            }

            var capsule = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImportBuilder.PrefabPath("Parts", "capsule_2m5"));
            if (capsule != null)
            {
                GameObject shell = Object.Instantiate(capsule);
                Bounds all = default;
                bool first = true;
                foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
                {
                    if (first) { all = r.bounds; first = false; } else { all.Encapsulate(r.bounds); }
                }

                log.AppendLine($"capsule_2m5 prefab bounds centre {all.center} size {all.size}");
                Object.DestroyImmediate(shell);
            }

            Debug.Log(log.ToString());
            Render(interior, view);
        }

        static string Path(Transform t)
        {
            string p = t.name;
            for (Transform parent = t.parent; parent != null; parent = parent.parent)
            {
                p = parent.name + "/" + p;
            }

            return p;
        }

        static void Render(GameObject interior, CockpitInteriorView view)
        {
            view.SetFloodlights(250f, 2500f);
            view.SetDisplayBrightness(1f);
            view.SetLampBrightness(1.6f);
            view.SetLamp(CockpitLamp.MasterCaution, true);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            HDAdditionalLightData data = sun.gameObject.AddComponent<HDAdditionalLightData>();
            HDAdditionalLightData.InitDefaultHDAdditionalLightData(data);
            sun.type = LightType.Directional;
            sun.lightUnit = UnityEngine.Rendering.LightUnit.Lux;
            sun.intensity = 100000f;
            data.EnableShadows(true);
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.75f, -0.35f, -0.55f));

            var go = new GameObject("Eye Camera");
            var camera = go.AddComponent<Camera>();
            go.AddComponent<HDAdditionalCameraData>();
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 1000f;
            camera.fieldOfView = 70f;
            go.transform.SetPositionAndRotation(view.EyePosition, view.EyeRotation);
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            string dir = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "Library/captures/cockpit_prefab");
            Directory.CreateDirectory(dir);
            for (int i = 0; i < 8; i++)
            {
                camera.Render();
            }

            RenderTexture.active = target;
            var texture = new Texture2D(1600, 900, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(System.IO.Path.Combine(dir, "eye.png"), texture.EncodeToPNG());
            Debug.Log("CockpitDiagnostics: wrote " + dir + "/eye.png");
        }
    }
}
