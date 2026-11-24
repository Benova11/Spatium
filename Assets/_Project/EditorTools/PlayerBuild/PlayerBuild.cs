using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Spatium.EditorTools.Setup;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Build.AnalyzeRules;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Spatium.EditorTools.Build
{
    /// <summary>
    /// The macOS player build (S6 T7): re-asserts the setup builder's player settings (IL2CPP, Metal), runs the Addressables analysis rules
    /// (duplicate dependencies), builds the Addressables content, then a macOS Standalone IL2CPP player (Apple silicon) from the build scenes.
    /// <c>-smoke</c> adds <c>SPATIUM_SMOKE</c> (the <c>Spatium.Diagnostics</c> assembly and its installer); <c>-development</c> makes a
    /// development player; <c>-buildOut &lt;Spatium.app&gt;</c> names the app (default <c>Builds/macOS/Spatium.app</c>, or
    /// <c>Builds/macOS/Spatium-Smoke.app</c>). Exits non-zero on any error. Headless: <c>tools/player/build-player.sh</c>.
    /// </summary>
    public static class PlayerBuild
    {
        public const string SmokeDefine = "SPATIUM_SMOKE";
        const string Tag = "PlayerBuild: ";

        public static void Run()
        {
            int code;
            try
            {
                code = Build() ? 0 : 1;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                code = 1;
            }

            Debug.Log(Tag + "finished with code " + code);
            EditorApplication.Exit(code);
        }

        static bool Build()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool smoke = args.Contains("-smoke");
            bool development = args.Contains("-development");
            string app = Value(args, "-buildOut") ?? (smoke ? "Builds/macOS/Spatium-Smoke.app" : "Builds/macOS/Spatium.app");
            string reports = Path.GetDirectoryName(Path.GetFullPath(app))!;
            Directory.CreateDirectory(reports);

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            {
                Debug.LogError(Tag + $"the active build target is {EditorUserBuildSettings.activeBuildTarget}; run with -buildTarget OSXUniversal.");
                return false;
            }

            // A scripts-only run is a compile check: it must not write project settings.
            bool scriptsOnly = args.Contains("-scriptsOnly");
            if (!scriptsOnly)
            {
                SpatiumProjectSetup.ApplyPlayerSettings();
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
                AssetDatabase.SaveAssets();
            }

            string[] defines = smoke ? new[] { SmokeDefine } : Array.Empty<string>();
            if (!CompilesForThePlayer(defines, smoke))
            {
                return false;
            }

            if (scriptsOnly)
            {
                return true;
            }

            Analyze(Path.Combine(reports, "addressables-analysis.txt"));

            var clock = Stopwatch.StartNew();
            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult content);
            if (!string.IsNullOrEmpty(content.Error))
            {
                Debug.LogError(Tag + "Addressables content build failed: " + content.Error);
                return false;
            }

            long bundleBytes = content.AssetBundleBuildResults.Sum(b => new FileInfo(b.FilePath).Exists ? new FileInfo(b.FilePath).Length : 0);
            Debug.Log(Tag + $"Addressables content: {content.AssetBundleBuildResults.Count} bundles, {bundleBytes / 1048576.0:F1} MB, {clock.Elapsed.TotalSeconds:F0} s");

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = app,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = defines,
            };
            Debug.Log(Tag + $"building {app} (scenes: {string.Join(", ", options.scenes)}; smoke {smoke}; development {development}; " +
                      $"backend {PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone)}; " +
                      $"graphics {string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneOSX))}; " +
                      $"stripping {PlayerSettings.GetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone)})");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log(Tag + $"result {summary.result}: {summary.totalSize / 1048576.0:F1} MB in {summary.totalTime.TotalSeconds:F0} s, " +
                      $"{summary.totalErrors} errors, {summary.totalWarnings} warnings -> {summary.outputPath}");
            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0)
            {
                foreach (BuildStep step in report.steps)
                {
                    foreach (BuildStepMessage message in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                    {
                        Debug.Log(Tag + $"error in '{step.name}': {message.content}");
                    }
                }

                return false;
            }

            return true;
        }

        /// <summary>
        /// Compiles the player's scripts with the variant's defines before the long steps (the editor never compiles the smoke code), and checks
        /// the assembly list: <c>Spatium.Diagnostics</c> is in the smoke variant and nowhere else (rules §12).
        /// </summary>
        static bool CompilesForThePlayer(string[] defines, bool smoke)
        {
            var settings = new UnityEditor.Build.Player.ScriptCompilationSettings
            {
                group = BuildTargetGroup.Standalone,
                target = BuildTarget.StandaloneOSX,
                extraScriptingDefines = defines,
            };
            UnityEditor.Build.Player.ScriptCompilationResult result =
                UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings, "Temp/PlayerScriptCheck");
            string[] ours = result.assemblies.Where(a => a.StartsWith("Spatium.", StringComparison.Ordinal)).OrderBy(a => a).ToArray();
            Debug.Log(Tag + $"player scripts: {result.assemblies.Count} assemblies; ours: {string.Join(" ", ours)}");
            if (result.assemblies.Count == 0)
            {
                Debug.LogError(Tag + "the player scripts did not compile.");
                return false;
            }

            if (ours.Contains("Spatium.Diagnostics.dll") != smoke)
            {
                Debug.LogError(Tag + $"Spatium.Diagnostics {(smoke ? "missing from the smoke" : "in a shipping")} build.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// The Addressables analysis rules that find assets built twice — into two bundles, into a bundle and the player's own data (the
        /// preloaded root scope and the Boot scene), or into a bundle and Resources. Reported to a file and summarised; not auto-fixed (the fix
        /// moves assets into a new group, a content layout decision).
        /// </summary>
        static void Analyze(string reportPath)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            var text = new StringBuilder();
            foreach (AnalyzeRule rule in new AnalyzeRule[] { new CheckBundleDupeDependencies(), new CheckSceneDupeDependencies(), new CheckResourcesDupeDependencies() })
            {
                List<AnalyzeRule.AnalyzeResult> results = rule.RefreshAnalysis(settings);
                List<AnalyzeRule.AnalyzeResult> found = results.Where(r => !r.resultName.Contains("No issues found")).ToList();
                text.AppendLine($"== {rule.ruleName}: {found.Count} result(s)");
                foreach (AnalyzeRule.AnalyzeResult result in found)
                {
                    text.AppendLine(result.resultName);
                }

                Debug.Log(Tag + $"analysis '{rule.ruleName}': {found.Count} result(s){(found.Count > 0 ? ", first: " + string.Join(" | ", found.Take(5).Select(r => r.resultName)) : string.Empty)}");
                rule.ClearAnalysis();
            }

            File.WriteAllText(reportPath, text.ToString());
            Debug.Log(Tag + "analysis written to " + reportPath);
        }

        static string Value(string[] args, string flag)
        {
            int index = Array.IndexOf(args, flag);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
