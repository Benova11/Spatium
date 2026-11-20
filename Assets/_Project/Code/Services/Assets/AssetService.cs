using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

namespace Spatium.Services.Assets
{
    /// <summary>
    /// <see cref="IAssetService"/> over Addressables. Owns the handle cache: one handle per address,
    /// released by address, and everything released on dispose. A load that fails or is cancelled
    /// is evicted and released, so the next request retries instead of reading a dead handle.
    /// </summary>
    public sealed class AssetService : IAssetService, IAssetServiceInitializer, IDisposable
    {
        readonly Dictionary<string, AsyncOperationHandle> _handles = new(StringComparer.Ordinal);
        bool _initialized;

        public async UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return;
            }

            await Addressables.InitializeAsync().ToUniTask(cancellationToken: cancellationToken);
            _initialized = true;
        }

        public async UniTask<T> LoadAsync<T>(string address, CancellationToken cancellationToken = default)
            where T : UnityEngine.Object
        {
            if (!_handles.TryGetValue(address, out var handle))
            {
                handle = Addressables.LoadAssetAsync<T>(address);
                _handles.Add(address, handle);
            }

            try
            {
                if (!handle.IsDone)
                {
                    await handle.ToUniTask(cancellationToken: cancellationToken);
                }

                if (handle.Status == AsyncOperationStatus.Failed)
                {
                    throw handle.OperationException
                        ?? new InvalidOperationException($"Loading address '{address}' failed.");
                }
            }
            catch
            {
                Evict(address, handle);
                throw;
            }

            return handle.Result as T
                ?? throw new InvalidOperationException($"Address '{address}' is loaded as {handle.Result?.GetType().Name}, not {typeof(T).Name}.");
        }

        public void Release(string address)
        {
            if (_handles.TryGetValue(address, out var handle))
            {
                Evict(address, handle);
            }
        }

        public async UniTask LoadSceneAsync(string address, CancellationToken cancellationToken = default)
        {
            await Addressables.LoadSceneAsync(address, LoadSceneMode.Single).ToUniTask(cancellationToken: cancellationToken);
        }

        public void Dispose()
        {
            foreach (var handle in _handles.Values)
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }

            _handles.Clear();
        }

        void Evict(string address, AsyncOperationHandle handle)
        {
            _handles.Remove(address);
            if (handle.IsValid())
            {
                Addressables.Release(handle);
            }
        }
    }
}
