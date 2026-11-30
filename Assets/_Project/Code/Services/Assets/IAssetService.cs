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

        /// <summary>
        /// Loads a scene in single mode. A scene beside the running one is <see cref="IAdditiveScenes"/>'s; every such scene goes with
        /// this load and is forgotten by it, so it can be loaded again.
        /// </summary>
        UniTask LoadSceneAsync(string address, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Scenes loaded beside the running one, by address (S8 T6: the launch scene under the company's screens) — its own small role, so
    /// the many readers of <see cref="IAssetService"/> do not carry it. One instance per address; it stays until
    /// <see cref="UnloadAsync"/>, or a single-mode load, which takes every scene with it.
    /// </summary>
    public interface IAdditiveScenes
    {
        UniTask LoadAsync(string address, CancellationToken cancellationToken = default);

        /// <summary>Unloads a scene loaded by <see cref="LoadAsync"/>; nothing happens when it is not loaded.</summary>
        UniTask UnloadAsync(string address);
    }
}
