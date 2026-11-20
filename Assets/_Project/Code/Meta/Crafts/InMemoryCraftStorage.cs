using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Meta.Crafts
{
    /// <summary>An <see cref="ICraftStorage"/> in memory (tests; the engine side writes the file-system one under the save root). The async forms complete at once.</summary>
    public sealed class InMemoryCraftStorage : ICraftStorage
    {
        readonly Dictionary<string, string> _files = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<string> ListIds()
        {
            var ids = new List<string>(_files.Keys);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        public bool TryRead(string craftId, out string content) => _files.TryGetValue(craftId ?? string.Empty, out content);

        public bool Write(string craftId, string content)
        {
            if (string.IsNullOrEmpty(craftId))
            {
                return false;
            }

            _files[craftId] = content;
            return true;
        }

        public bool Delete(string craftId) => craftId != null && _files.Remove(craftId);

        public UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) => UniTask.FromResult(ListIds());

        public UniTask<string> ReadAsync(string craftId, CancellationToken cancellationToken) =>
            UniTask.FromResult(TryRead(craftId, out string content) ? content : null);

        public UniTask<bool> WriteAsync(string craftId, string content, CancellationToken cancellationToken) => UniTask.FromResult(Write(craftId, content));

        public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken)
        {
            IReadOnlyList<string> ids = ListIds();
            var documents = new List<KeyValuePair<string, string>>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                documents.Add(new KeyValuePair<string, string>(ids[i], _files[ids[i]]));
            }

            return UniTask.FromResult<IReadOnlyList<KeyValuePair<string, string>>>(documents);
        }

        public UniTask<bool> DeleteAsync(string craftId, CancellationToken cancellationToken) => UniTask.FromResult(Delete(craftId));
    }
}
