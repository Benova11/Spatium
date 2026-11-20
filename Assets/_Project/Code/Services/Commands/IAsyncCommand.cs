using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Commands
{
    /// <summary>An asynchronous unit of work — one step of a startup sequence (rules Sec.3).</summary>
    public interface IAsyncCommand
    {
        UniTask ExecuteAsync(CancellationToken cancellationToken = default);
    }
}
