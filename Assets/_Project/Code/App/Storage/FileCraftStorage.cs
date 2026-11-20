using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Meta.Crafts;
using Spatium.Services.Storage;

namespace Spatium.App.Storage
{
    /// <summary>
    /// Meta's <see cref="ICraftStorage"/> on the file system: <c>&lt;craft id&gt;.craft.json</c> under the craft folder
    /// (<c>SPATIUM_SAVE_ROOT/Craft</c>, else <c>persistentDataPath/Craft</c>), through the <see cref="ITextFileStore"/> wrapper —
    /// atomic writes, sidecars (the thumbnail) deleted with the craft. A pass-through adapter: it lives with the composition
    /// root because Meta's contract and the Services wrapper meet only here (Services never references Meta).
    /// Threading: only the async forms' I/O runs on the thread pool; the library deserializes and registers missing parts on
    /// the main thread when they complete (the part catalog and the analysis graph are main-thread only).
    /// </summary>
    public sealed class FileCraftStorage : ICraftStorage
    {
        /// <summary>A craft file's extension.</summary>
        public const string Extension = ".craft.json";

        readonly ITextFileStore _files;

        public FileCraftStorage(ITextFileStore files)
        {
            _files = files;
        }

        public IReadOnlyList<string> ListIds() => _files.ListIds();

        public bool TryRead(string craftId, out string content) => _files.TryRead(craftId, out content);

        public bool Write(string craftId, string content) => _files.Write(craftId, content);

        public bool Delete(string craftId) => _files.Delete(craftId);

        public UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) => _files.ListIdsAsync(cancellationToken);

        public UniTask<string> ReadAsync(string craftId, CancellationToken cancellationToken) => _files.ReadAsync(craftId, cancellationToken);

        public UniTask<bool> WriteAsync(string craftId, string content, CancellationToken cancellationToken) =>
            _files.WriteAsync(craftId, content, cancellationToken);

        public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken) => _files.ReadAllAsync(cancellationToken);

        public UniTask<bool> DeleteAsync(string craftId, CancellationToken cancellationToken) => _files.DeleteAsync(craftId, cancellationToken);
    }
}
