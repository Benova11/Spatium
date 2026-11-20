namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IAppVersion"/>
    /// <remarks>The player's version (Player Settings), read once at construction.</remarks>
    public sealed class UnityAppVersion : IAppVersion
    {
        public UnityAppVersion()
        {
            Version = UnityEngine.Application.version;
        }

        public string Version { get; }
    }
}
