using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Where flight saves live, as text by slot id (the craft storage's pattern). The engine side implements it on the file system under the
    /// save root (<c>&lt;slot&gt;.save.json</c>, atomic writes: a temporary file, then replace); tests use a folder of their own. The async
    /// forms do only the I/O off the main thread.
    /// </summary>
    public interface ISaveStorage
    {
        /// <summary>The stored text of <paramref name="slotId"/>, read on the calling thread; false if it does not exist or cannot be read.</summary>
        bool TryRead(string slotId, out string content);

        /// <summary>Stores <paramref name="content"/> under <paramref name="slotId"/>, replacing any, off the main thread; false when the write failed (nothing changed).</summary>
        UniTask<bool> WriteAsync(string slotId, string content, CancellationToken cancellationToken);

        /// <summary><see cref="TryRead"/> off the main thread; null when the save does not exist or cannot be read.</summary>
        UniTask<string> ReadAsync(string slotId, CancellationToken cancellationToken);

        /// <summary>Every stored save (id → text; null text when it cannot be read), in one job off the main thread.</summary>
        UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken);

        /// <summary>Removes a save and its sidecars off the main thread; false if it did not exist.</summary>
        UniTask<bool> DeleteAsync(string slotId, CancellationToken cancellationToken);
    }
}
