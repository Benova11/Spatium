using System;
using System.Collections.Generic;
using Spatium.Gameplay.Bodies;
using Spatium.Services.Rendering;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the universe content: planet sky materials and profiles, the Sun/Earth/Moon body assets, the
    /// universe asset and the sandbox sky volume profile. Assets are the home of their numbers once created
    /// (rules §9); this only creates what is missing, unless run with <c>-forceContent</c>.
    /// Body values: JPL/IERS/Meeus as cited in <c>Tests/EditMode/Core/TestBodies.cs</c> (identical values; the derivation of
    /// the Moon's elements at the game epoch is written out there). Existing assets keep their numbers: re-run with
    /// <c>-forceContent</c> after a value changes here.
    /// </summary>
    public static class UniverseContentBuilder
    {
        /// <summary>
        /// The star map's brightest texels, nits (one home for the three sky materials): invisible at sunlit exposures, out at a
        /// dark-adapted one (an airless body's shadow) — the mood board's "stars only when the Sun is out of the picture".
        /// </summary>
        const float StarIntensity = 0.1f;

        const string Art = "Assets/_Project/Art/";
        const string Data = "Assets/_Project/ScriptableObjects/";
        public const string UniversePath = Data + "Universe/Universe.asset";
        public const string SkyVolumeProfilePath = "Assets/_Project/Settings/Sky/SandboxSky.asset";

        const double AstronomicalUnit = 1.495978707e11;
        const double Day = 86400.0;

        /// <summary>The game epoch, 2031-03-18 14:40, s after J2000: the Moon's element epoch (mirrored in the Core tests) and, shifted to TT, the session start.</summary>
        static readonly double GameEpoch =
            (new DateTime(2031, 3, 18, 14, 40, 0, DateTimeKind.Utc) - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalSeconds;

        [MenuItem("Spatium/Content/Build universe")]
        public static void Build()
        {
            SkyPlanetProfile earthSky = BuildEarthSky();
            SkyPlanetProfile moonSky = BuildMoonSky();
            SkyPlanetProfile voidSky = BuildVoidSky();

            CelestialBodyAsset sun = Body("Sun", null, voidSky, new Color(1f, 0.93f, 0.7f),
                mu: 1.32712440018e20, radius: 6.957e8, atmosphere: 0, rotationPeriod: 25.38 * Day, rotationAtEpoch: 0,
                pole: SunPole(), a: 0, e: 0, i: 0, lan: 0, argPe: 0, m0: 0, epoch: 0, surfaceCeiling: 0, datum: "DATUM");

            // Earth turns at the stellar day (ERA rate): the frame is J2000-fixed with no precession.
            const double earthMu = 3.986004418e14;
            double obliquity = 23.4392911 * Math.PI / 180.0;
            CelestialBodyAsset earth = Body("Earth", sun, earthSky, new Color(0.36f, 0.76f, 0.81f),
                mu: earthMu, radius: 6.3781366e6, atmosphere: 140000, rotationPeriod: 86164.0989, rotationAtEpoch: 280.46061837,
                pole: (0, Math.Sin(obliquity), Math.Cos(obliquity)),
                a: 1.00000261 * AstronomicalUnit, e: 0.01671123, i: 0, lan: 0, argPe: 102.93768193, m0: 100.46457166 - 102.93768193,
                epoch: 0, surfaceCeiling: 100000, datum: "ASL");

            // Moon: mean elements at the game epoch (Meeus ch. 47 precessed to J2000), synchronous rotation at its Kepler
            // period, rotation angle at J2000 putting body +X toward the Earth on average (TestBodies has the derivation).
            const double moonMu = 4.902800e12, moonA = 3.84748e8, moonNode = 240.9829105, moonTilt = 1.543 * Math.PI / 180.0;
            double node = moonNode * Math.PI / 180.0;
            double moonRotation = 2.0 * Math.PI * Math.Sqrt(moonA * moonA * moonA / (earthMu + moonMu));
            CelestialBodyAsset moon = Body("Moon", earth, moonSky, new Color(0.78f, 0.78f, 0.76f),
                mu: moonMu, radius: 1.7374e6, atmosphere: 0, rotationPeriod: moonRotation, rotationAtEpoch: 157.3546651,
                pole: (-Math.Sin(moonTilt) * Math.Sin(node), Math.Sin(moonTilt) * Math.Cos(node), Math.Cos(moonTilt)),
                a: moonA, e: 0.0549, i: 5.145, lan: moonNode, argPe: 31.8345016, m0: 24.2705533,
                epoch: GameEpoch, surfaceCeiling: 15000, datum: "DATUM");

            BuildEarthAtmosphere(earth);
            ContentUtil.Write(earth, ("_mapTexture", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Planets/Earth/earth_day.jpg")));
            ContentUtil.Write(moon, ("_mapTexture", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Planets/Moon/moon_color.jpg")));
            BuildMoonTerrain(moon);
            BuildEarthSea(earth);
            LunarSurfaceBuilder.Build(moon, earth);
            BuildMapMaterials();

            var universe = ContentUtil.LoadOrCreate<UniverseAsset>(UniversePath, out bool created);
            if (created || ContentUtil.Force)
            {
                // 2031-03-18 14:40 UTC: mid-morning at the launch site, Moon well placed for a later transfer.
                // Simulation time is TT: the session starts at 14:40:00 UTC, which is this much later on the TT scale.
                double start = GameEpoch + TimeScales.TerrestrialMinusUtcSeconds;
                ContentUtil.WriteList(universe, "_bodies", new UnityEngine.Object[] { sun, earth, moon });
                ContentUtil.Write(universe,
                    ("_launchBody", earth),
                    ("_launchLatitudeDegrees", 28.5),
                    ("_launchLongitudeDegrees", -80.56),
                    ("_launchAltitude", 5.85), // the pad's vehicle plane (7.05 m) less the engines' overhang below the stack: puts the apron at sea level
                    ("_startTime", start));
            }

            BuildSkyVolumeProfile();
            AssetDatabase.SaveAssets();
            Debug.Log("[UniverseContentBuilder] Universe content ready.");
        }

        /// <summary>
        /// The Earth's sea (M5 brief §G): the NASA GPM IMERG land/sea mask at 0.1°, converted by <c>tools/art/fetch-landsea.sh</c>
        /// (provenance: Art/Planets/PROVENANCE.md), made addressable and named on the body. Missing (Git LFS not checked out): left off
        /// with a warning — the Earth is then all land.
        /// </summary>
        static void BuildEarthSea(CelestialBodyAsset earth)
        {
            const string file = Art + "Planets/Earth/earth_landsea_01deg.bytes", address = "Terrain/Earth/LandSea";
            string guid = AssetDatabase.AssetPathToGUID(file);
            if (string.IsNullOrEmpty(guid))
            {
                Debug.LogWarning($"[UniverseContentBuilder] {file} is missing (run tools/art/fetch-landsea.sh or check out Git LFS): the Earth is all land.");
                earth.EditorAuthorLandSeaMask("");
                EditorUtility.SetDirty(earth);
                return;
            }

            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
            entry.address = address;
            EditorUtility.SetDirty(settings);
            earth.EditorAuthorLandSeaMask(address);
            EditorUtility.SetDirty(earth);
        }

        /// <summary>
        /// The Moon's ground (M4 brief §E): NASA LRO LOLA LDEM_16 globally, an SLDEM2015 band ±6° about the equator and an LDEM_256 tile over SW Mare Tranquillitatis,
        /// converted by <c>tools/art/fetch-lola.sh</c> (provenance: Art/Planets/PROVENANCE.md), made addressable and listed on
        /// the body, global first. A grid not checked out (Git LFS) is left off with a warning: the Moon then keeps the
        /// analytic sphere. The Earth has none (flat ground and its pad).
        /// </summary>
        static void BuildMoonTerrain(CelestialBodyAsset moon)
        {
            (string file, string address)[] grids =
            {
                (Art + "Planets/Moon/moon_lola_ldem16.bytes", "Terrain/Moon/LDEM16"),
                // The reference orbit's ground track: SLDEM2015 at 64 px/deg for ±6° of latitude (blended over the global grid, under the tile).
                (Art + "Planets/Moon/moon_sldem2015_band64.bytes", "Terrain/Moon/Band64"),
                (Art + "Planets/Moon/moon_lola_tranquillitatis_256.bytes", "Terrain/Moon/Tranquillitatis256"),
            };

            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            var addresses = new System.Collections.Generic.List<string>();
            foreach ((string file, string address) in grids)
            {
                string guid = AssetDatabase.AssetPathToGUID(file);
                if (string.IsNullOrEmpty(guid))
                {
                    Debug.LogWarning($"[UniverseContentBuilder] {file} is missing (run tools/art/fetch-lola.sh or check out Git LFS): left off the Moon.");
                    continue;
                }

                AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
                entry.address = address;
                addresses.Add(address);
            }

            EditorUtility.SetDirty(settings);
            moon.EditorAuthorHeightGrids(addresses.ToArray());
            EditorUtility.SetDirty(moon);
        }

        /// <summary>
        /// The Earth's air: the US Standard Atmosphere 1976 (NOAA-S/T 76-1562) — seven layers to 86 km geometric with its
        /// constants, then the 1976 table's state every 10 km from 90 to 140 km as the exponential tail (fit and error:
        /// <c>Tests/EditMode/Core/TestBodies.EarthAtmosphere</c>, the mirror). Written when the body is created or forced, and
        /// whenever the asset has no profile yet (assets made before the atmosphere existed).
        /// </summary>
        static void BuildEarthAtmosphere(CelestialBodyAsset earth)
        {
            if (!(earth.Atmosphere == null || earth.Atmosphere.Layers.Count == 0 || ContentUtil.Force))
            {
                return;
            }

            earth.EditorAuthorAtmosphere(new CelestialBodyAsset.AtmosphereProfile(
                101325.0, 287.05287, 1.4, 9.80665, 6356766.0, 86000.0,
                new List<CelestialBodyAsset.Layer>
                {
                    new CelestialBodyAsset.Layer(0, 288.15, -0.0065),
                    new CelestialBodyAsset.Layer(11000, 216.65, 0),
                    new CelestialBodyAsset.Layer(20000, 216.65, 0.001),
                    new CelestialBodyAsset.Layer(32000, 228.65, 0.0028),
                    new CelestialBodyAsset.Layer(47000, 270.65, 0),
                    new CelestialBodyAsset.Layer(51000, 270.65, -0.0028),
                    new CelestialBodyAsset.Layer(71000, 214.65, -0.002),
                },
                new List<CelestialBodyAsset.TailNode>
                {
                    new CelestialBodyAsset.TailNode(90000, 186.867, 1.8435e-1, 3.4400e-6),
                    new CelestialBodyAsset.TailNode(100000, 195.081, 3.2012e-2, 5.6044e-7),
                    new CelestialBodyAsset.TailNode(110000, 240.000, 7.1493e-3, 9.6734e-8),
                    new CelestialBodyAsset.TailNode(120000, 360.000, 2.5366e-3, 2.2199e-8),
                    new CelestialBodyAsset.TailNode(130000, 469.268, 1.2503e-3, 8.1494e-9),
                    new CelestialBodyAsset.TailNode(140000, 559.627, 7.2029e-4, 3.8313e-9),
                }));
            EditorUtility.SetDirty(earth);
        }

        static (double, double, double) SunPole()
        {
            double tilt = 7.25 * Math.PI / 180.0, node = 75.76 * Math.PI / 180.0;
            return (Math.Sin(tilt) * Math.Sin(node), -Math.Sin(tilt) * Math.Cos(node), Math.Cos(tilt));
        }

        static CelestialBodyAsset Body(string name, CelestialBodyAsset parent, SkyPlanetProfile sky, Color mapColour,
            double mu, double radius, double atmosphere, double rotationPeriod, double rotationAtEpoch,
            (double x, double y, double z) pole, double a, double e, double i, double lan, double argPe, double m0,
            double epoch, double surfaceCeiling, string datum)
        {
            var asset = ContentUtil.LoadOrCreate<CelestialBodyAsset>($"{Data}Universe/{name}.asset", out bool created);
            if (created || ContentUtil.Force)
            {
                ContentUtil.Write(asset,
                    ("_id", name.ToLowerInvariant()), ("_displayName", name), ("_parent", parent),
                    ("_gravitationalParameter", mu), ("_radius", radius), ("_atmosphereHeight", atmosphere),
                    ("_siderealRotationPeriod", rotationPeriod), ("_rotationAngleAtEpochDegrees", rotationAtEpoch),
                    ("_poleX", pole.x), ("_poleY", pole.y), ("_poleZ", pole.z),
                    ("_semiMajorAxis", a), ("_eccentricity", e), ("_inclinationDegrees", i),
                    ("_longitudeOfAscendingNodeDegrees", lan), ("_argumentOfPeriapsisDegrees", argPe), ("_meanAnomalyAtEpochDegrees", m0), ("_elementsEpoch", epoch),
                    ("_skyProfile", sky), ("_mapColour", mapColour), ("_surfaceFrameCeiling", surfaceCeiling), ("_altitudeDatumLabel", datum));
            }

            return asset;
        }

        static Material SkyMaterial(string path, out bool created)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            created = material == null;
            if (created)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                material = new Material(Shader.Find("Spatium/Sky/PlanetSky"));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        static SkyPlanetProfile Profile(string name, Material material, float airDensity, bool volumetricClouds)
        {
            var profile = ContentUtil.LoadOrCreate<SkyPlanetProfile>($"{Data}Sky/{name}SkyProfile.asset", out bool created);
            if (created || ContentUtil.Force)
            {
                ContentUtil.Write(profile, ("_planetMaterial", material), ("_airDensity", airDensity), ("_volumetricClouds", volumetricClouds));
            }

            return profile;
        }

        /// <summary>The Earth's land albedo over the day map's (PlanetSky.shader _LandGain; its one home).</summary>
        const float EarthLandGain = 2.6f;

        static SkyPlanetProfile BuildEarthSky()
        {
            Material material = SkyMaterial(Art + "Planets/Earth/EarthSky.mat", out bool created);
            if (created || ContentUtil.Force)
            {
                material.SetTexture("_SurfaceDay", ContentUtil.ImportTexture(Art + "Planets/Earth/earth_day.jpg", 16384, true, false));
                material.SetTexture("_SurfaceNight", ContentUtil.ImportTexture(Art + "Planets/Earth/earth_night.jpg", 8192, true, false));
                material.SetTexture("_CloudMap", ContentUtil.ImportTexture(Art + "Planets/Earth/earth_clouds.png", 8192, false, false));
                material.SetTexture("_StarMap", ContentUtil.ImportTexture(Art + "Sky/starmap_4k.exr", 2048, false, true));
                material.SetFloat("_StarIntensity", StarIntensity);
                SetDetail(material, "_DetailNear", "_DetailNearMean", Art + "Terrain/sandy_gravel_02_diff_2k.jpg");
                SetDetail(material, "_DetailFar", "_DetailFarMean", Art + "Terrain/aerial_grass_rock_diff_2k.jpg");
                material.SetFloat("_HasClouds", 1f);
                material.SetFloat("_HasOcean", 1f);
                EditorUtility.SetDirty(material);
            }

            // Blue Marble's land is a display image, about a third as bright as the ground (S6 T10: under the air's in-scatter from altitude
            // it read as the same blue as the sea): the map's land is brought to a vegetated coast's reflectance, ~0.05–0.12.
            material.SetFloat("_LandGain", EarthLandGain);
            // The night sky's glow: airglow and unresolved starlight ≈ 2.5e-4 cd/m² at the zenith (21.6 mag/arcsec²), four times that at the
            // horizon; Florida's Space Coast towns light a dome inland ≈ 0.06 cd/m² at the horizon (a Bortle 5–6 sky toward Cocoa and Titusville).
            material.SetVector("_NightGlow", new Vector4(3e-4f, 4f, 0.06f, 0.6f));
            EditorUtility.SetDirty(material);
            return Profile("Earth", material, 1f, true);
        }

        /// <summary>Assigns a tiling detail texture and its mean colour (the shader divides by it, so detail only modulates).</summary>
        static void SetDetail(Material material, string textureProperty, string meanProperty, string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != 8)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.isReadable = false;
                importer.SaveAndReimport();
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            material.SetTexture(textureProperty, texture);

            // Mean colour from the smallest mip, read back through a temporary render target.
            RenderTexture target = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(texture, target);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false, false);
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            pixel.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            material.SetColor(meanProperty, pixel.GetPixel(0, 0));
            UnityEngine.Object.DestroyImmediate(pixel);
        }

        static SkyPlanetProfile BuildMoonSky()
        {
            Material material = SkyMaterial(Art + "Planets/Moon/MoonSky.mat", out bool created);
            if (created || ContentUtil.Force)
            {
                material.SetTexture("_SurfaceDay", ContentUtil.ImportTexture(Art + "Planets/Moon/moon_color.jpg", 8192, true, false));
                material.SetTexture("_StarMap", ContentUtil.ImportTexture(Art + "Sky/starmap_4k.exr", 2048, false, true));
                material.SetFloat("_StarIntensity", StarIntensity);
                material.SetFloat("_HasClouds", 0f);
                material.SetFloat("_HasOcean", 0f);
                material.SetFloat("_NightIntensity", 0f);
                EditorUtility.SetDirty(material);
            }

            return Profile("Moon", material, 0f, false);
        }

        static SkyPlanetProfile BuildVoidSky()
        {
            Material material = SkyMaterial(Art + "Sky/VoidSky.mat", out bool created);
            if (created || ContentUtil.Force)
            {
                material.SetTexture("_StarMap", ContentUtil.ImportTexture(Art + "Sky/starmap_4k.exr", 2048, false, true));
                material.SetFloat("_StarIntensity", StarIntensity);
                material.SetColor("_SurfaceTint", Color.black);
                material.SetFloat("_HasClouds", 0f);
                material.SetFloat("_HasOcean", 0f);
                material.SetFloat("_NightIntensity", 0f);
                EditorUtility.SetDirty(material);
            }

            return Profile("Void", material, 0f, false);
        }

        static void BuildSkyVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SkyVolumeProfilePath);
            if (profile != null && !ContentUtil.Force)
            {
                EnsureCameraLook(profile);
                return;
            }

            if (profile != null)
            {
                AssetDatabase.DeleteAsset(SkyVolumeProfilePath);
            }

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SkyVolumeProfilePath)!);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, SkyVolumeProfilePath);

            var environment = Add<VisualEnvironment>(profile);
            environment.skyType.Override((int)SkyType.PhysicallyBased);
            environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            environment.renderingSpace.Override(RenderingSpace.World);
            environment.centerMode.Override(VisualEnvironment.PlanetMode.Manual);

            var sky = Add<PhysicallyBasedSky>(profile);
            sky.type.Override(PhysicallyBasedSkyModel.Custom);
            sky.groundTint.Override(Color.white);

            var clouds = Add<VolumetricClouds>(profile);
            clouds.enable.Override(false);
            clouds.cloudControl.Override(VolumetricClouds.CloudControl.Simple);
            clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            clouds.bottomAltitude.Override(1800f);
            clouds.altitudeRange.Override(2600f);

            var exposure = Add<Exposure>(profile);
            exposure.mode.Override(ExposureMode.Automatic);
            exposure.limitMin.Override(14.3f);
            exposure.limitMax.Override(15.2f);
            exposure.compensation.Override(0f);

            var shadows = Add<HDShadowSettings>(profile);
            // Distances and resolutions come from the graphics quality tier at session start (rules §13).
            shadows.cascadeShadowSplitCount.Override(4);

            var tonemapping = Add<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = Add<Bloom>(profile);
            bloom.intensity.Override(0.12f);
            bloom.threshold.Override(1.0f);

            EnsureCameraLook(profile);
            EditorUtility.SetDirty(profile);
        }

        /// <summary>
        /// The camera's lens on the Earth (Sprint 6 T2), kept on an existing profile too: a tighter bloom (a plume or the Sun clipped
        /// by the camera glows round its edge, it does not wash the frame), and no motion blur (S6 T10). Object motion blur stayed after the
        /// camera's own was turned off, and it is wrong for this world: the floating origin moves every body-fixed renderer through the scene
        /// each frame (the terrain patches smeared into streaks under a climbing lander), a vehicle crosses kilometres of scene between
        /// shifts, and HDRP's blur samples the velocity with a per-pixel noise that only TAA would average — there is none, so a paused frame
        /// or a screenshot showed the lander as a stippled, striped blob.
        /// </summary>
        static void EnsureCameraLook(VolumeProfile profile)
        {
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.scatter.Override(0.5f);
                EditorUtility.SetDirty(bloom);
            }

            if (!profile.TryGet(out MotionBlur blur))
            {
                blur = Add<MotionBlur>(profile);
            }

            // The air's aerial perspective on everything drawn as geometry (S6 T10). There was no Fog override anywhere, so HDRP applied the
            // physically based sky's in-scatter only to the sky's own ground: the site's ground patch, the vehicles, the towers and the
            // near sea were drawn as if in vacuum next to a sky planet seen through the air — from altitude the patch stood out as an
            // un-hazed square in a hazy land (the seam's measured cause). With fog on, HDRP evaluates the same atmosphere along every
            // opaque's and the sea's view ray; the fog's own height fog is made negligible (a mean free path of 10,000 km).
            if (!profile.TryGet(out Fog fog))
            {
                fog = Add<Fog>(profile);
            }

            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(false);
            fog.meanFreePath.Override(1e7f);
            fog.baseHeight.Override(0f);
            fog.maximumHeight.Override(1f);
            fog.maxFogDistance.Override(5e6f);
            EditorUtility.SetDirty(fog);

            // The volumetric clouds over geometry (S6 T10): their half-resolution checkerboard, composited with perceptual blending against
            // the depth of the ground under them, stayed a stipple along the cloud bases over the site's patch in a still frame.
            if (profile.TryGet(out VolumetricClouds clouds))
            {
                clouds.perceptualBlending.Override(0f);
                EditorUtility.SetDirty(clouds);
            }

            blur.intensity.Override(0f);
            blur.maximumVelocity.Override(96f);
            blur.cameraMotionBlur.Override(false);
            EditorUtility.SetDirty(blur);
            EditorUtility.SetDirty(profile);
        }

        public const string MapBodyMaterialPath = Art + "Map/MapBody.mat";
        public const string MapLineMaterialPath = Art + "Map/MapLine.mat";
        public const string MapPatternLineMaterialPath = Art + "Map/MapLinePattern.mat";
        public const string MapLongDashPath = Art + "Map/MapDashLong.asset";
        public const string MapShortDashPath = Art + "Map/MapDashShort.asset";
        public const string MapDotsPath = Art + "Map/MapDots.asset";
        public const string MapVolumeProfilePath = "Assets/_Project/Settings/Sky/MapView.asset";

        static void BuildMapMaterials()
        {
            foreach (string path in new[] { MapBodyMaterialPath, MapLineMaterialPath })
            {
                if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                    AssetDatabase.CreateAsset(new Material(Shader.Find("HDRP/Unlit")), path);
                }
            }

            // Dashed map lines (planning UX §3.3): HDRP/Unlit, alpha-clipped, its colour map a one-row dash texture tiled along
            // the line (the map line's colour comes from its property block). The textures' on/off pixels match MapSettings.
            BuildDash(MapLongDashPath, 8, 6);
            BuildDash(MapShortDashPath, 4, 4);
            BuildDash(MapDotsPath, 2, 3);
            if (AssetDatabase.LoadAssetAtPath<Material>(MapPatternLineMaterialPath) == null || ContentUtil.Force)
            {
                var pattern = AssetDatabase.LoadAssetAtPath<Material>(MapPatternLineMaterialPath);
                if (pattern == null)
                {
                    pattern = new Material(Shader.Find("HDRP/Unlit"));
                    AssetDatabase.CreateAsset(pattern, MapPatternLineMaterialPath);
                }

                pattern.SetFloat("_AlphaCutoffEnable", 1f);
                pattern.SetFloat("_AlphaCutoff", 0.5f);
                pattern.EnableKeyword("_ALPHATEST_ON");
                pattern.SetTexture("_UnlitColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(MapLongDashPath));
                EditorUtility.SetDirty(pattern);
            }

            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(MapVolumeProfilePath) == null)
            {
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, MapVolumeProfilePath);
                var environment = Add<VisualEnvironment>(profile);
                environment.skyType.Override(0); // none: the map has no sky
                var exposure = Add<Exposure>(profile);
                exposure.mode.Override(ExposureMode.Fixed);
                exposure.fixedExposure.Override(0f);
                EditorUtility.SetDirty(profile);
            }
        }

        /// <summary>A one-row dash texture: <paramref name="on"/> opaque white texels, then <paramref name="off"/> clear ones, repeating.</summary>
        static void BuildDash(string path, int on, int off)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null && !ContentUtil.Force)
            {
                return;
            }

            AssetDatabase.DeleteAsset(path);
            var texture = new Texture2D(on + off, 1, TextureFormat.RGBA32, false)
            {
                name = System.IO.Path.GetFileNameWithoutExtension(path),
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point,
            };

            for (int x = 0; x < on + off; x++)
            {
                texture.SetPixel(x, 0, x < on ? Color.white : new Color(1f, 1f, 1f, 0f));
            }

            texture.Apply();
            AssetDatabase.CreateAsset(texture, path);
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
