using System.Runtime.InteropServices;

namespace Spatium.Services.Runtime
{
    /// <inheritdoc cref="IBuildIdentity"/>
    /// <remarks>Reads <c>Application.version</c>, <c>Application.buildGUID</c> and the platform once, on the main thread, at construction.</remarks>
    public sealed class UnityBuildIdentity : IBuildIdentity
    {
        public UnityBuildIdentity()
        {
            string guid = UnityEngine.Application.isEditor || string.IsNullOrEmpty(UnityEngine.Application.buildGUID) ? "editor" : UnityEngine.Application.buildGUID;
            Build = UnityEngine.Application.version + "+" + guid;
            Platform = UnityEngine.Application.platform + "/" + RuntimeInformation.ProcessArchitecture;
        }

        public string Build { get; }

        public string Platform { get; }
    }
}
