using System;

namespace Spatium.Core.Bodies
{
    /// <summary>The reference <see cref="ILaunchSite"/> (immutable; the engine side maps a site asset into it).</summary>
    public sealed class LaunchSite : ILaunchSite
    {
        public LaunchSite(string id, string name, BodyId body, GeodeticCoordinate location)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A launch site needs an id.", nameof(id));
            if (body.IsNone) throw new ArgumentException("A launch site is on a body.", nameof(body));
            Id = id;
            Name = name ?? id;
            Body = body;
            Location = location;
        }

        public string Id { get; }
        public string Name { get; }
        public BodyId Body { get; }
        public GeodeticCoordinate Location { get; }
    }
}
