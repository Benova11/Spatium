using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Runtime
{
    /// <summary>The application's own lifetime, wrapped (rules §10): quitting the game.</summary>
    public interface IApplicationLifetime
    {
        /// <summary>
        /// Quits the player; in the editor, leaves play mode. Work that must land first (<see cref="IQuitFinisher"/>: a settings write just
        /// made) is finished before, within a bound, so the main thread is never held indefinitely.
        /// </summary>
        void Quit();
    }

    /// <summary>Something that has work to finish before the application quits (a pending file write). Main thread.</summary>
    public interface IQuitFinisher
    {
        /// <summary>Completes once nothing is pending; gives up when <paramref name="cancellationToken"/> is cancelled (the quit's bound).</summary>
        UniTask FinishAsync(CancellationToken cancellationToken);
    }
}
