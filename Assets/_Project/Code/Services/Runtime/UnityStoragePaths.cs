using System;

namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IStoragePaths"/>
    /// <remarks>Reads the environment and <c>Application.persistentDataPath</c> once, on the main thread, at construction.</remarks>
    public sealed class UnityStoragePaths : IStoragePaths
    {
        public UnityStoragePaths()
        {
            CraftDirectory = StoragePathPolicy.CraftDirectory(
                Environment.GetEnvironmentVariable(StoragePathPolicy.SaveRootVariable), UnityEngine.Application.persistentDataPath);
        }

        public string CraftDirectory { get; }
    }
}
