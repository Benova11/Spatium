using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>
    /// The reference <see cref="IHeightFieldSource"/>/<see cref="IHeightFieldRegistry"/>: one committed field per body (looked up,
    /// never iterated) and the staged ones in a list, in the order they arrived (iterated deterministically by the commit phase).
    /// </summary>
    public sealed class HeightFieldRegistry : IHeightFieldSource, IHeightFieldRegistry
    {
        readonly Dictionary<BodyId, BodyHeightField> _fields = new Dictionary<BodyId, BodyHeightField>();
        readonly List<BodyId> _stagedBodies = new List<BodyId>();
        readonly List<BodyHeightField> _staged = new List<BodyHeightField>();

        public void Register(BodyId body, BodyHeightField field)
        {
            if (field == null)
            {
                throw new ArgumentNullException(nameof(field));
            }

            int at = _stagedBodies.IndexOf(body);
            if (at >= 0)
            {
                _staged[at] = field;
                return;
            }

            _stagedBodies.Add(body);
            _staged.Add(field);
        }

        public int StagedCount => _stagedBodies.Count;

        public BodyId StagedBody(int index, out BodyHeightField field)
        {
            field = _staged[index];
            return _stagedBodies[index];
        }

        public void CommitStaged(BodyId body)
        {
            int at = _stagedBodies.IndexOf(body);
            if (at < 0)
            {
                return;
            }

            _fields[body] = _staged[at];
            _stagedBodies.RemoveAt(at);
            _staged.RemoveAt(at);
        }

        public bool TryGet(BodyId body, out BodyHeightField field) => _fields.TryGetValue(body, out field);
    }
}
