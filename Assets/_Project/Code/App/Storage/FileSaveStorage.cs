using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Meta.Saves;
using Spatium.Services.Storage;

namespace Spatium.App.Storage
{
    /// <summary>
    /// Meta's <see cref="ISaveStorage"/> on the file system: <c>&lt;slot&gt;.save.json</c> under the saves folder
    /// (<c>SPATIUM_SAVE_ROOT/Saves</c>, else <c>persistentDataPath/Saves</c>), through the <see cref="ITextFileStore"/> wrapper — atomic
    /// writes (a temporary file flushed, then replace: never a half-written save), sidecars deleted with the save. A pass-through adapter
    /// in the composition root, where Meta's contract and the Services wrapper meet (as <see cref="FileCraftStorage"/>).
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        readonly ITextFileStore _files;

        public FileSaveStorage(ITextFileStore files)
        {
            _files = files;
        }

        public bool TryRead(string slotId, out string content) => _files.TryRead(slotId, out content);

        public UniTask<bool> WriteAsync(string slotId, string content, CancellationToken cancellationToken) => _files.WriteAsync(slotId, content, cancellationToken);

        public UniTask<string> ReadAsync(string slotId, CancellationToken cancellationToken) => _files.ReadAsync(slotId, cancellationToken);

        public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken) => _files.ReadAllAsync(cancellationToken);

        public UniTask<bool> DeleteAsync(string slotId, CancellationToken cancellationToken) => _files.DeleteAsync(slotId, cancellationToken);
    }
}
