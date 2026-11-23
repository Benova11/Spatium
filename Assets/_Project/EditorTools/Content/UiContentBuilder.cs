using Spatium.Gameplay.Hud;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the UI's generated assets (ADR-0022): the HUD tunables, the panel settings the HUD documents render with
    /// (1920×1080 reference, scale with screen size, expand — so 16:10 grows taller and ultrawide wider, spec §2.1), the
    /// theme, and the text settings whose fallback font supplies the glyphs IBM Plex Mono lacks (U+202F, the spec's
    /// digit-group separator). Creates what is missing; <c>-forceContent</c> rewrites.
    /// </summary>
    public static class UiContentBuilder
    {
        const string Ui = "Assets/_Project/UI/";
        public const string HudSettingsPath = "Assets/_Project/ScriptableObjects/Config/HudSettings.asset";
        public const string PanelSettingsPath = Ui + "Settings/HudPanelSettings.asset";
        public const string TextSettingsPath = Ui + "Settings/HudTextSettings.asset";
        public const string ThemePath = Ui + "Styles/SpatiumTheme.tss";
        public const string FlightHudPath = Ui + "Hud/FlightHud.uxml";
        public const string MapOverlayPath = Ui + "Map/MapOverlay.uxml";
        public const string AssemblyScreenPath = Ui + "Assembly/AssemblyScreen.uxml";
        public const string EntryScreenPath = Ui + "Entry/EntryScreen.uxml";
        public const string FlightMenuPath = Ui + "Hud/FlightMenu.uxml";

        /// <summary>The save / load and settings pages (living-vehicle UX §11.3, §12; S6 T6b), shared by the entry screen and the flight menu.</summary>
        public const string SaveScreenPath = Ui + "Hud/SaveScreen.uxml";
        public const string SettingsScreenPath = Ui + "Hud/SettingsScreen.uxml";

        /// <summary>A page's own UI document on the HUD's panel, drawn over the menus (S6 T6b), with its view bound to it.</summary>
        public static T CreatePage<T>(string name, string uxmlPath, int sortingOrder) where T : MonoBehaviour
        {
            var pageObject = new GameObject(name);
            var document = pageObject.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            document.sortingOrder = sortingOrder;
            var view = pageObject.AddComponent<T>();
            ContentUtil.Write(view, ("_document", document));
            return view;
        }
        const string FallbackFontPath = Ui + "Fonts/IBMPlexSans-Fallback.asset";
        const string FallbackSourcePath = Ui + "Fonts/IBMPlexSans-Regular.ttf";

        /// <summary>Characters the HUD prints that the mono face lacks; baked into the fallback so play never edits it.</summary>
        const string FallbackCharacters = "  Δ−—×°";

        [MenuItem("Spatium/Content/Build UI")]
        public static void Build()
        {
            ContentUtil.LoadOrCreateSettings<HudSettings>(HudSettingsPath);
            FontAsset fallback = BuildFallbackFont();
            PanelTextSettings text = BuildTextSettings(fallback);
            BuildPanelSettings(text);
            AssetDatabase.SaveAssets();
            Debug.Log("[UiContentBuilder] UI content ready.");
        }

        static FontAsset BuildFallbackFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(FallbackFontPath);
            if (existing != null && !ContentUtil.Force)
            {
                return existing;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(FallbackFontPath);
            }

            var source = AssetDatabase.LoadAssetAtPath<Font>(FallbackSourcePath)
                ?? throw new System.InvalidOperationException($"Font not found: {FallbackSourcePath}");
            // A small atlas: it holds only the handful of glyphs below (sampled at 36 pt, SDF, so any size renders crisp).
            FontAsset font = FontAsset.CreateFontAsset(source, 36, 4, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 128, 128,
                AtlasPopulationMode.Dynamic, true);
            font.name = "IBMPlexSans-Fallback";
            font.TryAddCharacters(FallbackCharacters, out _);
            AssetDatabase.CreateAsset(font, FallbackFontPath);
            foreach (Texture2D atlas in font.atlasTextures)
            {
                if (atlas != null && !AssetDatabase.Contains(atlas))
                {
                    atlas.name = font.name + " Atlas";
                    AssetDatabase.AddObjectToAsset(atlas, font);
                }
            }

            if (font.material != null && !AssetDatabase.Contains(font.material))
            {
                font.material.name = font.name + " Material";
                AssetDatabase.AddObjectToAsset(font.material, font);
            }

            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }

        static PanelTextSettings BuildTextSettings(FontAsset fallback)
        {
            var text = ContentUtil.LoadOrCreate<PanelTextSettings>(TextSettingsPath, out bool created);
            if (created || ContentUtil.Force || !text.fallbackFontAssets.Contains(fallback))
            {
                text.fallbackFontAssets = new System.Collections.Generic.List<FontAsset> { fallback };
                EditorUtility.SetDirty(text);
            }

            return text;
        }

        static void BuildPanelSettings(PanelTextSettings text)
        {
            var panel = ContentUtil.LoadOrCreate<PanelSettings>(PanelSettingsPath, out bool created);
            if (!created && !ContentUtil.Force)
            {
                return;
            }

            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath)
                ?? throw new System.InvalidOperationException($"Theme not found: {ThemePath}");
            panel.textSettings = text;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            panel.clearColor = false;
            panel.sortingOrder = 0;
            EditorUtility.SetDirty(panel);
        }
    }
}
