using System.Collections.Generic;
using Spatium.Meta.Crafts;
using Spatium.Services.Storage;

namespace Spatium.App.Storage
{
    /// <summary>
    /// Meta's <see cref="ICraftStorage"/> on the file system: <c>&lt;craft id&gt;.craft.json</c> under the craft folder
    /// (<c>SPATIUM_SAVE_ROOT/Craft</c>, else <c>persistentDataPath/Craft</c>), through the <see cref="ITextFileStore"/> wrapper —
    /// atomic writes, sidecars (the thumbnail) deleted with the craft. A pass-through adapter: it lives with the composition
    /// root because Meta's contract and the Services wrapper meet only here (Services never references Meta).
    /// The calls are synchronous like the contract; the UI calls the library off the main thread (UniTask thread pool).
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
    }
}
