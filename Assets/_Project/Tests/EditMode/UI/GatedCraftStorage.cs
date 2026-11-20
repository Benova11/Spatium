using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Meta.Crafts;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>
    /// An in-memory <see cref="ICraftStorage"/> whose next async write can be held open (<see cref="HoldNextWrite"/>) until the
    /// test releases it (<see cref="ReleaseWrite"/>): a save "in flight".
    /// </summary>
    public sealed class GatedCraftStorage : ICraftStorage
    {
        readonly InMemoryCraftStorage _files = new InMemoryCraftStorage();
        UniTaskCompletionSource<bool> _held;
        bool _holdNext;
        string _heldId, _heldContent;

        /// <summary>The next <see cref="WriteAsync"/> waits for <see cref="ReleaseWrite"/>.</summary>
        public void HoldNextWrite() => _holdNext = true;

        /// <summary>Completes the held write (stored, reported as written).</summary>
        public void ReleaseWrite()
        {
            UniTaskCompletionSource<bool> held = _held;
            _held = null;
            _files.Write(_heldId, _heldContent);
            held.TrySetResult(true);
        }

        public IReadOnlyList<string> ListIds() => _files.ListIds();

        public bool TryRead(string craftId, out string content) => _files.TryRead(craftId, out content);

        public bool Write(string craftId, string content) => _files.Write(craftId, content);

        public bool Delete(string craftId) => _files.Delete(craftId);

        public UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) => _files.ListIdsAsync(cancellationToken);

        public UniTask<string> ReadAsync(string craftId, CancellationToken cancellationToken) => _files.ReadAsync(craftId, cancellationToken);

        public UniTask<bool> WriteAsync(string craftId, string content, CancellationToken cancellationToken)
        {
            if (!_holdNext)
            {
                return _files.WriteAsync(craftId, content, cancellationToken);
            }

            _holdNext = false;
            _heldId = craftId;
            _heldContent = content;
            _held = new UniTaskCompletionSource<bool>();
            return _held.Task;
        }

        public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken) => _files.ReadAllAsync(cancellationToken);

        public UniTask<bool> DeleteAsync(string craftId, CancellationToken cancellationToken) => _files.DeleteAsync(craftId, cancellationToken);
    }
}
