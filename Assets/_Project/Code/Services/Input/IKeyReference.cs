using System.Collections.Generic;

namespace Spatium.Services.Input
{
    /// <summary>One row of the key reference (living-vehicle UX §12): its group (Flight, Map, Cockpit, Assembly), what it does, and its keys.</summary>
    public readonly struct KeyReferenceRow
    {
        public KeyReferenceRow(string group, string action, string keys)
        {
            Group = group;
            Action = action;
            Keys = keys;
        }

        public string Group { get; }
        public string Action { get; }

        /// <summary>The keys as the current keyboard layout names them (<c>W / S</c>, <c>Alt+U</c>, <c>Ctrl/Cmd+Z</c>).</summary>
        public string Keys { get; }
    }

    /// <summary>Something that has key bindings to list (the sandbox's and the hall's input adapters).</summary>
    public interface IKeyReferenceSource
    {
        /// <summary>Appends this adapter's rows, grouped, in reading order.</summary>
        void DescribeKeys(List<KeyReferenceRow> rows);
    }

    /// <summary>
    /// The key reference (living-vehicle UX §12; S6 T6b): every binding, read-only, grouped Flight / Map / Cockpit / Assembly, with the
    /// physical key names of the current layout (no remapping in the slice).
    /// </summary>
    public interface IKeyReference
    {
        IReadOnlyList<KeyReferenceRow> Rows { get; }
    }

    /// <inheritdoc cref="IKeyReference"/>
    /// <remarks>Built from the adapters' own bindings when first read (the bindings are the one home of the keys; the labels are <see cref="KeyReferenceLabels"/>).</remarks>
    public sealed class KeyReference : IKeyReference
    {
        readonly IKeyReferenceSource[] _sources;
        List<KeyReferenceRow> _rows;

        /// <param name="sources">The adapters, in the reference's group order (the sandbox's, then the hall's); written out by the composition root.</param>
        public KeyReference(params IKeyReferenceSource[] sources)
        {
            _sources = sources;
        }

        public IReadOnlyList<KeyReferenceRow> Rows
        {
            get
            {
                if (_rows == null)
                {
                    _rows = new List<KeyReferenceRow>();
                    foreach (IKeyReferenceSource source in _sources)
                    {
                        source.DescribeKeys(_rows);
                    }
                }

                return _rows;
            }
        }
    }
}
