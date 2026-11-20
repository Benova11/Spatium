using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Assets
{
    /// <summary>Brings the asset system up. Held only by <c>InitAssetServiceCommand</c>.</summary>
    public interface IAssetServiceInitializer
    {
        UniTask InitializeAsync(CancellationToken cancellationToken = default);
    }
}
