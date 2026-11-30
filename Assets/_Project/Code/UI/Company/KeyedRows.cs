using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>
    /// A list of elements kept by key (S8 T4; the screens' review found lists torn down and built again at every event): a row whose
    /// key is still in the list is the same element, re-worded in place; only a new key builds one and only a key that left removes
    /// one. Between <see cref="Begin"/> and <see cref="End"/> the caller names the rows in order.
    /// </summary>
    public sealed class KeyedRows<TRow> where TRow : VisualElement
    {
        readonly VisualElement _parent;
        readonly Func<TRow> _create;
        readonly Dictionary<string, TRow> _rows = new Dictionary<string, TRow>(StringComparer.Ordinal);
        readonly List<string> _keys = new List<string>(), _gone = new List<string>();
        int _next;

        public KeyedRows(VisualElement parent, Func<TRow> create)
        {
            _parent = parent ?? throw new ArgumentNullException(nameof(parent));
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public int Count => _keys.Count;

        public void Begin()
        {
            _next = 0;
            _keys.Clear();
        }

        /// <summary>The row for <paramref name="key"/>, at the next place in the list: the one it had, or a new one.</summary>
        public TRow Row(string key)
        {
            if (!_rows.TryGetValue(key, out TRow row))
            {
                row = _create();
                _rows[key] = row;
            }

            if (_parent.IndexOf(row) != _next)
            {
                _parent.Insert(Math.Min(_next, _parent.childCount), row);
            }

            _next++;
            _keys.Add(key);
            return row;
        }

        /// <summary>The row at a place in the list last named; null when there is none.</summary>
        public TRow At(int index) => index >= 0 && index < _keys.Count ? _rows[_keys[index]] : null;

        /// <summary>Rows not named since <see cref="Begin"/> leave the list.</summary>
        public void End()
        {
            if (_rows.Count == _keys.Count)
            {
                return;
            }

            _gone.Clear();
            foreach (KeyValuePair<string, TRow> pair in _rows)
            {
                if (!_keys.Contains(pair.Key))
                {
                    _gone.Add(pair.Key);
                }
            }

            for (int i = 0; i < _gone.Count; i++)
            {
                _rows[_gone[i]].RemoveFromHierarchy();
                _rows.Remove(_gone[i]);
            }
        }
    }
}
