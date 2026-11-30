using System;

namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IStoragePaths"/>
    /// <remarks>Reads the environment and <c>Application.persistentDataPath</c> once, on the main thread, at construction.</remarks>
    public sealed class UnityStoragePaths : IStoragePaths
    {
        public UnityStoragePaths()
        {
            string saveRoot = Environment.GetEnvironmentVariable(StoragePathPolicy.SaveRootVariable);
            CraftDirectory = StoragePathPolicy.CraftDirectory(saveRoot, UnityEngine.Application.persistentDataPath);
            SaveDirectory = StoragePathPolicy.SaveDirectory(saveRoot, UnityEngine.Application.persistentDataPath);
            SettingsDirectory = StoragePathPolicy.SettingsDirectory(saveRoot, UnityEngine.Application.persistentDataPath);
            PlaytestDirectory = StoragePathPolicy.PlaytestDirectory(saveRoot, UnityEngine.Application.persistentDataPath);
        }

        public string CraftDirectory { get; }

        public string SaveDirectory { get; }

        public string SettingsDirectory { get; }

        public string PlaytestDirectory { get; }
    }
}
