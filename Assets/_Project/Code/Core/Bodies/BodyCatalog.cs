using System;
using System.Collections.Generic;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// The reference <see cref="IBodyCatalog"/>. Validates the hierarchy (unique ids, exactly one root, every
    /// parent present, no cycles, positive semi-major axes), orders it parents-before-children and derives
    /// each body's sphere-of-influence radius a·(μ/μ_parent)^(2/5).
    /// </summary>
    public sealed class BodyCatalog : IBodyCatalog
    {
        static readonly IReadOnlyList<BodyId> NoChildren = Array.Empty<BodyId>();

        readonly CelestialBodyDefinition[] _bodies;
        readonly Dictionary<BodyId, CelestialBodyDefinition> _byId;
        readonly Dictionary<BodyId, IReadOnlyList<BodyId>> _children;

        public BodyCatalog(IReadOnlyList<CelestialBodyDefinition> definitions)
        {
            if (definitions == null || definitions.Count == 0)
            {
                throw new ArgumentException("A body catalog needs at least one body.", nameof(definitions));
            }

            var authored = new Dictionary<BodyId, CelestialBodyDefinition>();
            var childLists = new Dictionary<BodyId, List<BodyId>>();
            BodyId root = BodyId.None;

            for (int i = 0; i < definitions.Count; i++)
            {
                CelestialBodyDefinition body = definitions[i] ?? throw new ArgumentException($"Body {i} is null.", nameof(definitions));
                if (authored.ContainsKey(body.Id))
                {
                    throw new ArgumentException($"Duplicate body id '{body.Id}'.", nameof(definitions));
                }

                authored.Add(body.Id, body);
                childLists.Add(body.Id, new List<BodyId>());
                if (body.IsRoot)
                {
                    if (!root.IsNone)
                    {
                        throw new ArgumentException($"Two root bodies: '{root}' and '{body.Id}'.", nameof(definitions));
                    }

                    root = body.Id;
                }
            }

            if (root.IsNone)
            {
                throw new ArgumentException("The catalog has no root body (a body without a parent).", nameof(definitions));
            }

            for (int i = 0; i < definitions.Count; i++)
            {
                CelestialBodyDefinition body = definitions[i];
                if (body.IsRoot)
                {
                    continue;
                }

                if (!authored.ContainsKey(body.Parent))
                {
                    throw new ArgumentException($"Body '{body.Id}' orbits unknown parent '{body.Parent}'.", nameof(definitions));
                }

                if (!(body.Orbit.SemiMajorAxis > 0) || !(body.Orbit.Eccentricity < 1.0))
                {
                    throw new ArgumentException($"Body '{body.Id}' needs a closed orbit (a > 0, e < 1).", nameof(definitions));
                }

                childLists[body.Parent].Add(body.Id);
            }

            // Breadth-first from the root: parents before children, siblings in authoring order. Anything not
            // reached sits on a cycle.
            _bodies = new CelestialBodyDefinition[definitions.Count];
            _byId = new Dictionary<BodyId, CelestialBodyDefinition>();
            _children = new Dictionary<BodyId, IReadOnlyList<BodyId>>();
            int count = 0;
            var queue = new Queue<BodyId>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                BodyId id = queue.Dequeue();
                CelestialBodyDefinition body = authored[id];
                double soi = body.IsRoot
                    ? double.PositiveInfinity
                    : body.Orbit.SemiMajorAxis * System.Math.Pow(body.GravitationalParameter / authored[body.Parent].GravitationalParameter, 0.4);
                CelestialBodyDefinition placed = body.WithSphereOfInfluenceRadius(soi);
                _bodies[count++] = placed;
                _byId.Add(id, placed);

                List<BodyId> children = childLists[id];
                _children.Add(id, children.ToArray());
                for (int c = 0; c < children.Count; c++)
                {
                    queue.Enqueue(children[c]);
                }
            }

            if (count != definitions.Count)
            {
                throw new ArgumentException("The body hierarchy has a cycle (some bodies are not reachable from the root).", nameof(definitions));
            }

            Root = root;
        }

        public IReadOnlyList<CelestialBodyDefinition> Bodies => _bodies;

        public BodyId Root { get; }

        public CelestialBodyDefinition Get(BodyId id)
        {
            if (_byId.TryGetValue(id, out CelestialBodyDefinition body))
            {
                return body;
            }

            throw new KeyNotFoundException($"Unknown body '{id}'.");
        }

        public bool Contains(BodyId id) => _byId.ContainsKey(id);

        public IReadOnlyList<BodyId> ChildrenOf(BodyId id) =>
            _children.TryGetValue(id, out IReadOnlyList<BodyId> children) ? children : NoChildren;
    }
}
