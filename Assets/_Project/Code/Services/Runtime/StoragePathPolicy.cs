using System.IO;

namespace Spatium.Services.Runtime
{
    /// <summary>
    /// The save root: <c>SPATIUM_SAVE_ROOT</c> when set (the gauntlet's per-worktree test isolation), else the platform's
    /// persistent data folder. A pure function over the raw facts; <see cref="UnityStoragePaths"/> feeds it once.
    /// </summary>
    public static class StoragePathPolicy
    {
        /// <summary>The environment variable that overrides the save root.</summary>
        public const string SaveRootVariable = "SPATIUM_SAVE_ROOT";

        /// <summary>The craft folder's name under the save root.</summary>
        public const string CraftFolder = "Craft";

        /// <summary>The flight saves' folder's name under the save root.</summary>
        public const string SaveFolder = "Saves";

        /// <summary>The flight saves' folder for this save-root override (null or blank when unset) and persistent data path.</summary>
        public static string SaveDirectory(string saveRootOverride, string persistentDataPath)
        {
            string root = string.IsNullOrWhiteSpace(saveRootOverride) ? persistentDataPath : saveRootOverride.Trim();
            return Path.Combine(root, SaveFolder);
        }

        /// <summary>The player's settings folder's name under the save root.</summary>
        public const string SettingsFolder = "Settings";

        /// <summary>
        /// The settings folder for this save-root override and persistent data path (S6 T6b): the save root's, so <c>SPATIUM_SAVE_ROOT</c>
        /// isolates a headless run's settings as it isolates its saves — a scenario never reads or writes the player's own.
        /// </summary>
        public static string SettingsDirectory(string saveRootOverride, string persistentDataPath)
        {
            string root = string.IsNullOrWhiteSpace(saveRootOverride) ? persistentDataPath : saveRootOverride.Trim();
            return Path.Combine(root, SettingsFolder);
        }

        /// <summary>The playtest logs' folder's name under the save root.</summary>
        public const string PlaytestFolder = "playtest";

        /// <summary>The playtest logs' folder for this save-root override and persistent data path (S8 T7): a headless run's logs stay with its saves.</summary>
        public static string PlaytestDirectory(string saveRootOverride, string persistentDataPath)
        {
            string root = string.IsNullOrWhiteSpace(saveRootOverride) ? persistentDataPath : saveRootOverride.Trim();
            return Path.Combine(root, PlaytestFolder);
        }

        /// <summary>The craft folder for this save-root override (null or blank when unset) and persistent data path.</summary>
        public static string CraftDirectory(string saveRootOverride, string persistentDataPath)
        {
            string root = string.IsNullOrWhiteSpace(saveRootOverride) ? persistentDataPath : saveRootOverride.Trim();
            return Path.Combine(root, CraftFolder);
        }
    }
}
