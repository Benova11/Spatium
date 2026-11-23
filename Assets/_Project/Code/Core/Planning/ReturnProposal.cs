namespace Spatium.Core.Planning
{
    /// <summary>
    /// A proposed return burn (TEI or a mid-course correction; M5 brief §B, UX §7.1/§7.5): the node's time and components (prograde,
    /// normal, radial, m/s, in the node's frame about <see cref="FrameBody"/>), and what the planner predicted for it — the entry time,
    /// the inertial γ at the interface and the vacuum perigee. An immutable value; <see cref="Found"/> false when no solution was found
    /// (the numbers are then the last iterate's).
    /// </summary>
    public readonly struct ReturnProposal
    {
        public ReturnProposal(bool found, double nodeTime, Bodies.BodyId frameBody, double prograde, double normal, double radial, double entryTime,
            double flightPathAngle, double perigeeAltitude, int iterations)
        {
            Found = found;
            NodeTime = nodeTime;
            FrameBody = frameBody;
            Prograde = prograde;
            Normal = normal;
            Radial = radial;
            EntryTime = entryTime;
            FlightPathAngle = flightPathAngle;
            PerigeeAltitude = perigeeAltitude;
            Iterations = iterations;
        }

        public bool Found { get; }

        /// <summary>The node's time, s.</summary>
        public double NodeTime { get; }

        /// <summary>The body whose frame the node's components are in (the vehicle's reference body at the node).</summary>
        public Bodies.BodyId FrameBody { get; }

        public double Prograde { get; }
        public double Normal { get; }
        public double Radial { get; }

        /// <summary>|Δv|, m/s.</summary>
        public double DeltaV => System.Math.Sqrt(Prograde * Prograde + Normal * Normal + Radial * Radial);

        /// <summary>The predicted entry-interface time, s (the perigee time when the path misses the interface).</summary>
        public double EntryTime { get; }

        /// <summary>The predicted inertial γ at the interface, rad (NaN when the path misses it).</summary>
        public double FlightPathAngle { get; }

        /// <summary>The predicted vacuum perigee above the parent's datum, m.</summary>
        public double PerigeeAltitude { get; }

        /// <summary>Solver iterations used (the cost: each is 3–4 predictions).</summary>
        public int Iterations { get; }

        public override string ToString() =>
            $"{(Found ? "found" : "not found")} at {NodeTime:F1} s: P {Prograde:F3} N {Normal:F3} R {Radial:F3} m/s; EI {EntryTime:F0} s, γ {FlightPathAngle * Math.MathD.RadiansToDegrees:F3}°, " +
            $"perigee {PerigeeAltitude / 1000:F2} km ({Iterations} iterations)";
    }
}
