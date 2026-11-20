using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Dev
{
    /// <summary>Sprint 1 spike (T1): HDRP physically based sky as a true-scale Earth, captured headlessly.</summary>
    static class SkySpike
    {
        const float EarthRadius = 6371000f;
        static GameObject s_cube;
        static PhysicallyBasedSky s_sky;

        static Texture ImportTexture(string path, int maxSize, bool srgb, TextureImporterShape shape, bool singleChannel)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = maxSize;
            importer.sRGBTexture = srgb;
            importer.textureShape = shape;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            if (singleChannel)
            {
                importer.textureType = TextureImporterType.SingleChannel;
            }
            if (shape == TextureImporterShape.TextureCube)
            {
                importer.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }

        static Material BuildEarthMaterial()
        {
            const string root = "Assets/_Project/Art/";
            var mat = new Material(Shader.Find("Spatium/Sky/PlanetSky"));
            mat.SetTexture("_SurfaceDay", ImportTexture(root + "Planets/Earth/earth_day.jpg", 16384, true, TextureImporterShape.Texture2D, false));
            mat.SetTexture("_SurfaceNight", ImportTexture(root + "Planets/Earth/earth_night.jpg", 8192, true, TextureImporterShape.Texture2D, false));
            mat.SetTexture("_CloudMap", ImportTexture(root + "Planets/Earth/earth_clouds.png", 8192, false, TextureImporterShape.Texture2D, false));
            mat.SetTexture("_StarMap", ImportTexture(root + "Sky/starmap_4k.exr", 2048, false, TextureImporterShape.TextureCube, false));
            return mat;
        }

        public static void Run()
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Library/captures/spike");
            Directory.CreateDirectory(outDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 120000f; // lux
            sunGo.transform.rotation = Quaternion.Euler(35f, 120f, 0f);
            var sunData = sunGo.AddComponent<HDAdditionalLightData>();
            sunData.interactsWithSky = true;

            var volumeGo = new GameObject("Sky Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;

            var env = profile.Add<VisualEnvironment>(true);
            env.skyType.value = (int)SkyType.PhysicallyBased;
            env.planetRadius.value = EarthRadius;
            env.renderingSpace.value = RenderingSpace.World;
            env.centerMode.value = VisualEnvironment.PlanetMode.Manual;
            env.planetCenter.value = new Vector3(0, -EarthRadius, 0);

            var sky = profile.Add<PhysicallyBasedSky>(true);
            sky.type.value = PhysicallyBasedSkyModel.EarthAdvanced;
            sky.groundTint.value = Color.white;
            sky.renderingMode.value = PhysicallyBasedSky.RenderingMode.Material;
            sky.material.value = BuildEarthMaterial();
            // Put the launch site (28.5 N, 80.6 W) under the camera: body-fixed <- scene.
            float lat = 28.5f * Mathf.Deg2Rad, lon = -80.6f * Mathf.Deg2Rad;
            var siteBody = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
            var sceneFromBody = Quaternion.FromToRotation(siteBody, Vector3.up);
            sky.material.value.SetMatrix("_BodyFromScene", Matrix4x4.Rotate(Quaternion.Inverse(sceneFromBody)));
            sky.material.value.SetMatrix("_StarsFromScene", Matrix4x4.identity);
            sky.material.value.SetFloat("_StarIntensity", 40f);
            s_sky = sky;

            var clouds = profile.Add<VolumetricClouds>(true);
            clouds.enable.value = true;
            clouds.cloudControl.value = VolumetricClouds.CloudControl.Simple;
            clouds.cloudPreset = VolumetricClouds.CloudPresets.Cloudy;

            var exposure = profile.Add<Exposure>(true);
            exposure.mode.value = ExposureMode.Fixed;
            exposure.fixedExposure.value = 14.5f;

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<HDAdditionalCameraData>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 100000f;
            cam.fieldOfView = 60f;

            s_cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s_cube.transform.localScale = new Vector3(4, 40, 4);

            Capture(cam, env, 2f, 5f, outDir, "pad");
            Capture(cam, env, 30000f, -10f, outDir, "30km");
            Capture(cam, env, 400000f, -25f, outDir, "400km");
            Capture(cam, env, 400000f, -70f, outDir, "400km_down");
            Capture(cam, env, 8000f, -15f, outDir, "8km");
            Capture(cam, env, 100000f, -30f, outDir, "100km");
            Capture(cam, env, 3000000f, -90f, outDir, "3Mm_down");
            Capture(cam, env, 30000000f, -90f, outDir, "30Mm_down");
            Capture(cam, env, 400000f, 30f, outDir, "400km_up");

            Debug.Log("SkySpike: done → " + outDir);
        }

        static void Capture(Camera cam, VisualEnvironment env, float altitude, float pitch, string outDir, string name)
        {
            // Floating origin: the camera stays at the scene origin; the planet moves.
            cam.transform.position = new Vector3(0, 0, -60);
            cam.transform.rotation = Quaternion.Euler(-pitch, 0, 0);
            env.planetCenter.value = new Vector3(0, -(EarthRadius + altitude), 0);
            s_cube.SetActive(altitude < 100f);

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            for (int i = 0; i < 40; i++)
            {
                cam.Render();
            }

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
        }
    }
}
