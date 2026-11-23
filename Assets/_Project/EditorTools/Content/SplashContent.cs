using Spatium.Gameplay.Sea;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The splash prefab (<c>FX/Splash</c>, <see cref="SplashView"/>; Sprint 5 T7, rebuilt T10), generated: a crown of droplets thrown up
    /// and out from the hull's rim, jets squeezed straight up, white water churned at the foot, a mist that drifts downwind and falls,
    /// foam flecks on the surface — each a world-space particle system in Spatium/FX/Spray (lit by the Sun and the sky, premultiplied
    /// over the scene). The droplet sheet is a generated texture (a small bright bead with a soft rim); the puffs are the art import's.
    /// </summary>
    static class SplashContent
    {
        public static void Build(string folder, Texture2D puff, System.Action<GameObject> save)
        {
            Texture2D droplet = Droplet($"{folder}/SprayDroplet.asset");
            Material drops = Spray(folder, "SprayDrops", droplet, dense: 0.1f, forward: 0.65f, thick: 3f);
            // Churned water and its mist in the billow sheet (tools/art/gen_billow.py): cauliflower shapes, not soft blobs.
            var billow = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtImportBuilder.BillowTexturePath);
            Material white = Spray(folder, "SprayWhiteWater", billow != null ? billow : puff, dense: 0.7f, forward: 0.5f, thick: 4f);
            Material mist = Spray(folder, "SprayMist", billow != null ? billow : puff, dense: 0f, forward: 0.7f, thick: 1f);
            Material foam = Spray(folder, "SprayFoam", puff, dense: 1f, forward: 0.3f, thick: 2f);
            var root = new GameObject("Splash");
            try
            {
                var view = root.AddComponent<SplashView>();

                // The crown: a ring of water thrown up and out from the rim at 50–70° (a cone round the hull), falling back.
                ParticleSystem crown = Particles(root.transform, "Crown", drops, 7000, ParticleSystemRenderMode.Stretch);
                ParticleSystem.MainModule main = crown.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 2.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
                main.gravityModifier = 1f;
                ParticleSystem.ShapeModule shape = crown.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 32f;
                shape.radius = 1.35f;
                shape.radiusThickness = 0.08f;
                shape.arc = 360f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                Fade(crown, 1f, 0.9f);
                // A sheet at launch (fragments long and wide enough to overlap), drops by the top of their flight.
                Grow(crown, 1.25f, 0.3f);
                Stretch(crown, 0.07f, 1.8f);

                // The jets: water squeezed straight up beside the hull, the tallest of the splash.
                ParticleSystem column = Particles(root.transform, "Column", drops, 1500, ParticleSystemRenderMode.Stretch);
                main = column.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
                main.gravityModifier = 1f;
                shape = column.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 5f;
                shape.radius = 1.2f;
                shape.radiusThickness = 0.15f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                Fade(column, 1f, 0.9f);
                Grow(column, 1.3f, 0.5f);
                Stretch(column, 0.08f, 1.8f);

                // White water at the foot: dense puffs heaving out of the impact, sinking back within a few seconds.
                ParticleSystem skirt = Particles(root.transform, "WhiteWater", white, 400, ParticleSystemRenderMode.Billboard);
                Sheet(skirt);
                main = skirt.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
                main.gravityModifier = 0.35f;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
                shape = skirt.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 60f;
                shape.radius = 1.4f;
                shape.radiusThickness = 0.2f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                Grow(skirt, 0.7f, 1.6f);
                Fade(skirt, 0.95f, 0.7f);

                // The mist: fine spray drifting off, spreading, settling back toward the sea.
                ParticleSystem spray = Particles(root.transform, "Mist", mist, 600, ParticleSystemRenderMode.Billboard);
                Sheet(spray);
                main = spray.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 7f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
                main.gravityModifier = 0.12f;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
                shape = spray.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 40f;
                shape.radius = 1.6f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                Grow(spray, 0.6f, 2.6f);
                ParticleSystem.LimitVelocityOverLifetimeModule drag = spray.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = 0.12f;
                drag.limit = 0.6f;
                Fade(spray, 0.42f, 0.5f);

                // Foam flecks thrown on the water round the hull (the lasting ring is the ocean shader's).
                ParticleSystem flecks = Particles(root.transform, "Foam", foam, 900, ParticleSystemRenderMode.HorizontalBillboard);
                main = flecks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(25f, 45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
                shape = flecks.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.6f;
                shape.radiusThickness = 0.3f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                shape.position = new Vector3(0f, 0.04f, 0f);
                drag = flecks.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = 0.05f;
                drag.limit = 0.05f;
                Grow(flecks, 0.8f, 2f);
                Fade(flecks, 0.75f, 0.7f);

                ContentUtil.Write(view, ("_crown", crown), ("_column", column), ("_skirt", skirt), ("_spray", spray), ("_foam", flecks),
                    ("_crownCount", 2000), ("_columnCount", 600), ("_skirtCount", 110), ("_sprayCount", 140), ("_foamCount", 160),
                    ("_crownSpeed", 9f), ("_columnSpeed", 13f));
                ContentUtil.WriteList(view, "_renderers", new Object[]
                {
                    crown.GetComponent<ParticleSystemRenderer>(), column.GetComponent<ParticleSystemRenderer>(), skirt.GetComponent<ParticleSystemRenderer>(),
                    spray.GetComponent<ParticleSystemRenderer>(), flecks.GetComponent<ParticleSystemRenderer>(),
                });
                save(root);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static Material Spray(string folder, string name, Texture texture, float dense, float forward, float thick)
        {
            string path = $"{folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.shader == null || material.shader.name != "Spatium/FX/Spray")
            {
                if (material != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }

                material = new Material(Shader.Find("Spatium/FX/Spray"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_MainTex", texture);
            material.SetFloat("_Dense", dense);
            material.SetFloat("_Forward", forward);
            material.SetFloat("_Thick", thick);
            material.SetFloat("_Ambient", 0.28f);
            material.SetFloat("_Radiance", 10000f);
            material.SetTexture("_Noise", LaunchCloudContent.BillowNoise());
            // Thin sheets (the crown, the jets) tear into drops; white water and mist break into lumps.
            material.SetFloat("_Tear", dense < 0.3f ? 0.75f : 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A droplet sheet: a bright bead with a soft rim (32², white, alpha falling off from the centre).</summary>
        static Texture2D Droplet(string path)
        {
            const int size = 32;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
                AssetDatabase.CreateAsset(texture, path);
            }

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.45f, 1f, r));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * a));
                }
            }

            texture.SetPixels32(pixels);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.Apply(true);
            EditorUtility.SetDirty(texture);
            return texture;
        }

        static ParticleSystem Particles(Transform parent, string name, Material material, int max, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startColor = Color.white;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = mode;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            return particles;
        }

        /// <summary>The billow sheet's four shapes: each particle takes one (the sheet is 2 × 2).</summary>
        static void Sheet(ParticleSystem particles)
        {
            ParticleSystem.TextureSheetAnimationModule sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.999f);
            sheet.cycleCount = 1;
        }

        static void Stretch(ParticleSystem particles, float velocityScale, float lengthScale)
        {
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
        }

        static void Grow(ParticleSystem particles, float from, float to)
        {
            ParticleSystem.SizeOverLifetimeModule grow = particles.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
        }

        static void Fade(ParticleSystem particles, float peak, float holdTo)
        {
            ParticleSystem.ColorOverLifetimeModule colour = particles.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(peak, 0f), new GradientAlphaKey(peak * holdTo, 0.4f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
        }
    }
}
