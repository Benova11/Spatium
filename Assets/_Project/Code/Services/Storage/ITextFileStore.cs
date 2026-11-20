using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Storage
{
    /// <summary>
    /// Text documents in one folder, by id (<c>&lt;id&gt;&lt;extension&gt;</c>) — the file system, wrapped (rules §10). Writes are
    /// atomic: the text goes to a temporary file first and is moved over the old one, so a failed write leaves the previous
    /// file whole and no partial file behind. The async forms run the same work on the thread pool. Ids are file-name safe
    /// (no path separators, no dots, not empty); any other id is refused. The async forms are the only ones to call from the
    /// main thread (only the I/O leaves it; their result comes back on the caller's context).
    /// </summary>
    public interface ITextFileStore
    {
        /// <summary>The ids of every stored document (any order).</summary>
        IReadOnlyList<string> ListIds();

        /// <summary>The text stored under <paramref name="id"/>, if it exists and can be read.</summary>
        bool TryRead(string id, out string content);

        /// <summary>Stores <paramref name="content"/> under <paramref name="id"/>, replacing any; false when the write failed (nothing changed).</summary>
        bool Write(string id, string content);

        /// <summary>
        /// Removes <paramref name="id"/> and its sidecar files <c>&lt;id&gt;.&lt;ext&gt;</c> (one extension: never another
        /// document's file); false if it did not exist.
        /// </summary>
        bool Delete(string id);

        /// <summary><see cref="ListIds"/> with the folder read off the main thread.</summary>
        UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken);

        /// <summary><see cref="TryRead"/> off the main thread; null when the document does not exist or cannot be read.</summary>
        UniTask<string> ReadAsync(string id, CancellationToken cancellationToken);

        /// <summary><see cref="Write"/> off the main thread.</summary>
        UniTask<bool> WriteAsync(string id, string content, CancellationToken cancellationToken);

        /// <summary>
        /// Every document (id → text; null text when it cannot be read), the folder listed and read in one thread-pool job — one
        /// hop back to the main thread however many documents there are.
        /// </summary>
        UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken);

        /// <summary><see cref="Delete"/> off the main thread.</summary>
        UniTask<bool> DeleteAsync(string id, CancellationToken cancellationToken);
    }
}
