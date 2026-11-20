using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Assets
{
    /// <summary>
    /// All content — prefabs, ScriptableObjects, audio, scenes — loads through here by address
    /// (rules Sec.8). Addressables is never called from anywhere else.
    /// </summary>
    public interface IAssetService
    {
        UniTask<T> LoadAsync<T>(string address, CancellationToken cancellationToken = default) where T : UnityEngine.Object;

        /// <summary>
        /// Releases the address. Not reference-counted yet: introduce counting before a second
        /// consumer shares an address.
        /// </summary>
        void Release(string address);

        /// <summary>Loads a scene in single mode. Additive scenes will need the handle kept.</summary>
        UniTask LoadSceneAsync(string address, CancellationToken cancellationToken = default);
    }
}
