using System;
using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>An <see cref="ICraftStorage"/> in memory (tests; the engine side writes the file-system one under the save root).</summary>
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
    }
}
