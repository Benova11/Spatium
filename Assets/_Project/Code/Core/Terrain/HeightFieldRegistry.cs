using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;

namespace Spatium.Core.Terrain
{
    /// <summary>The reference <see cref="IHeightFieldSource"/>/<see cref="IHeightFieldRegistry"/>: one field per body (looked up, never iterated).</summary>
    public sealed class HeightFieldRegistry : IHeightFieldSource, IHeightFieldRegistry
    {
        readonly Dictionary<BodyId, BodyHeightField> _fields = new Dictionary<BodyId, BodyHeightField>();

        public void Register(BodyId body, BodyHeightField field) => _fields[body] = field ?? throw new ArgumentNullException(nameof(field));

        public bool TryGet(BodyId body, out BodyHeightField field) => _fields.TryGetValue(body, out field);
    }
}
