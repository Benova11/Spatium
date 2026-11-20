namespace Spatium.Core.Contact
{
    /// <summary>The masses one contact point works against, kg (<see cref="ContactForces.Masses"/>).</summary>
    public readonly struct ContactMass
    {
        public ContactMass(double share, double apparent)
        {
            Share = share;
            Apparent = apparent;
        }

        /// <summary>M/n: the point's share of the vehicle's mass (the common bounce mode).</summary>
        public double Share { get; }

        /// <summary>The rigid body's apparent mass at the point along the normal, shared over n points (≤ <see cref="Share"/>).</summary>
        public double Apparent { get; }
    }
}
