using System;
using Spatium.Core.Bodies;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// A vehicle's target (UX §2, §7.4), an immutable value saved per vehicle (<c>VehicleState.Target</c>: a save needs
    /// <see cref="Kind"/>, <see cref="Body"/>, and for a site <see cref="Latitude"/> and <see cref="Longitude"/>).
    /// </summary>
    public readonly struct PlanTarget : IEquatable<PlanTarget>
    {
        public PlanTarget(TargetKind kind, BodyId body)
            : this(kind, body, 0.0, 0.0)
        {
        }

        public PlanTarget(TargetKind kind, BodyId body, double latitude, double longitude)
        {
            Kind = kind;
            Body = body;
            Latitude = latitude;
            Longitude = longitude;
        }

        /// <summary>The landing site at (<paramref name="latitude"/>, <paramref name="longitude"/>) on <paramref name="body"/>, rad (body-fixed).</summary>
        public static PlanTarget ForSite(BodyId body, double latitude, double longitude) => new PlanTarget(TargetKind.Site, body, latitude, longitude);

        /// <summary>No target.</summary>
        public static PlanTarget None => default;

        /// <summary>Targets <paramref name="body"/>.</summary>
        public static PlanTarget ForBody(BodyId body) => new PlanTarget(TargetKind.Body, body);

        public TargetKind Kind { get; }

        /// <summary>The target body (<see cref="TargetKind.Body"/>), or the site's body (<see cref="TargetKind.Site"/>); <see cref="BodyId.None"/> otherwise.</summary>
        public BodyId Body { get; }

        /// <summary>A site's latitude, rad (body-fixed; 0 otherwise).</summary>
        public double Latitude { get; }

        /// <summary>A site's longitude, rad (body-fixed, east positive; 0 otherwise).</summary>
        public double Longitude { get; }

        /// <summary>True for a landing site.</summary>
        public bool IsSite => Kind == TargetKind.Site;

        /// <summary>True for no target.</summary>
        public bool IsNone => Kind == TargetKind.None;

        public bool Equals(PlanTarget other) =>
            Kind == other.Kind && Body == other.Body && Latitude.Equals(other.Latitude) && Longitude.Equals(other.Longitude);
        public override bool Equals(object obj) => obj is PlanTarget other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Kind, Body, Latitude, Longitude);
        public static bool operator ==(PlanTarget a, PlanTarget b) => a.Equals(b);
        public static bool operator !=(PlanTarget a, PlanTarget b) => !a.Equals(b);
        public override string ToString() => IsNone ? "<no target>" : IsSite ? $"site {Body} {Latitude:R}, {Longitude:R}" : $"{Kind} {Body}";
    }
}
