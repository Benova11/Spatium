using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// Where craft files live, as text by craft id. The engine side implements it on the file system under the save root
    /// (<c>&lt;id&gt;.craft.json</c> + the thumbnail sidecar); <see cref="InMemoryCraftStorage"/> serves tests. The async forms
    /// do only the I/O off the main thread and complete back on the caller's context; the synchronous forms block.
    /// </summary>
    public interface ICraftStorage
    {
        /// <summary>The ids of every stored craft (any order).</summary>
        IReadOnlyList<string> ListIds();

        /// <summary>The stored text of <paramref name="craftId"/>, if it exists.</summary>
        bool TryRead(string craftId, out string content);

        /// <summary>Stores <paramref name="content"/> under <paramref name="craftId"/>, replacing any; false when the write failed.</summary>
        bool Write(string craftId, string content);

        /// <summary>Removes <paramref name="craftId"/>; false if it did not exist.</summary>
        bool Delete(string craftId);

        /// <summary><see cref="ListIds"/> with the folder read off the main thread.</summary>
        UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken);

        /// <summary><see cref="TryRead"/> off the main thread; null when the craft does not exist or cannot be read.</summary>
        UniTask<string> ReadAsync(string craftId, CancellationToken cancellationToken);

        /// <summary><see cref="Write"/> off the main thread.</summary>
        UniTask<bool> WriteAsync(string craftId, string content, CancellationToken cancellationToken);

        /// <summary>Every stored craft (id → text; null text when it cannot be read), listed and read in one job off the main thread.</summary>
        UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken);

        /// <summary><see cref="Delete"/> off the main thread.</summary>
        UniTask<bool> DeleteAsync(string craftId, CancellationToken cancellationToken);
    }
}
