using System;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// A body's entry interface and corridor (immutable data, on its <see cref="AtmosphereDefinition.Entry"/>; airless bodies and
    /// atmospheres without one use the Null Object <see cref="None"/>). The corridor is the band of flight-path angles at the
    /// interface that a capsule can fly: steeper overloads it (undershoot), shallower skips out (overshoot). Earth: interface
    /// 121.9 km, corridor −7.4° … −5.2° at 10.98 km/s, L/D 0.3 (Graves &amp; Harpold, "Apollo Experience Report — Mission Planning
    /// for Apollo Entry", NASA TN D-6725, 1972; flight-dynamics brief §F; (U) ±0.2°) ≈ vacuum perigee 12–68 km.
    /// <para>The shallow (skip-out) limit applies only to a super-circular entry: below the local circular speed √(μ/r_EI) a conic
    /// whose perigee lies under the interface cannot leave again (M5 brief finding 3; <c>Planning.EntryFitRule</c>).</para>
    /// <para>The angle at the interface from conservation of energy ε and angular momentum h (no propagation):
    /// v_EI = √(2(ε + μ/r_EI)), cos γ_EI = h/(r_EI·v_EI), γ_EI ≤ 0 inbound; undefined (NaN) when the conic's periapsis lies
    /// above the interface (h &gt; r_EI·v_EI).</para>
    /// </summary>
    public sealed class EntryCorridor
    {
        /// <summary>No entry interface: nothing is ever in the corridor.</summary>
        public static readonly EntryCorridor None = new EntryCorridor();

        EntryCorridor()
        {
            InterfaceAltitude = double.NaN;
            SteepLimit = double.NaN;
            ShallowLimit = double.NaN;
            Target = double.NaN;
        }

        /// <param name="interfaceAltitude">Entry interface above the reference radius, m (&gt; 0).</param>
        /// <param name="steepLimit">The steepest flyable flight-path angle at the interface, rad (&lt; 0).</param>
        /// <param name="shallowLimit">The shallowest, rad (steepLimit &lt; shallowLimit &lt; 0).</param>
        /// <param name="footprint">The entry's reference ranges (the predicted landing point); none when omitted.</param>
        /// <param name="target">The angle to aim for inside the corridor, rad (Earth −6.5°); the band's middle when NaN.</param>
        public EntryCorridor(double interfaceAltitude, double steepLimit, double shallowLimit, EntryFootprint footprint = null,
            double target = double.NaN)
        {
            Footprint = footprint;
            if (!(interfaceAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(interfaceAltitude));
            if (!(steepLimit < shallowLimit) || !(shallowLimit < 0)) throw new ArgumentException("The corridor needs steep < shallow < 0.");
            InterfaceAltitude = interfaceAltitude;
            SteepLimit = steepLimit;
            ShallowLimit = shallowLimit;
            Target = double.IsNaN(target) ? 0.5 * (steepLimit + shallowLimit) : target;
            if (!(Target >= steepLimit && Target <= shallowLimit)) throw new ArgumentOutOfRangeException(nameof(target), "The target lies inside the corridor.");
            Exists = true;
        }

        /// <summary>The angle to aim for at the interface, rad (Earth −6.5°; UX return-and-entry §7.2: the corridor gauge's target tick).</summary>
        public double Target { get; }

        /// <summary>The entry's reference ranges and duration; null when the body has none (no landing point is predicted).</summary>
        public EntryFootprint Footprint { get; }

        /// <summary>False for <see cref="None"/>.</summary>
        public bool Exists { get; }

        /// <summary>Entry interface above the reference radius, m; NaN for <see cref="None"/>.</summary>
        public double InterfaceAltitude { get; }

        /// <summary>The steepest flyable angle, rad (Earth −7.4°).</summary>
        public double SteepLimit { get; }

        /// <summary>The shallowest flyable angle, rad (Earth −5.2°).</summary>
        public double ShallowLimit { get; }

        /// <summary>
        /// The inbound flight-path angle at radius <paramref name="radius"/> of the conic with specific energy
        /// <paramref name="energy"/> (J/kg) and angular momentum <paramref name="angularMomentum"/> (m²/s) about a body of
        /// <paramref name="mu"/>: −acos(h/(r·v)), v = √(2(ε + μ/r)); NaN when the conic does not reach that radius.
        /// </summary>
        public static double FlightPathAngle(double mu, double energy, double angularMomentum, double radius)
        {
            double square = 2.0 * (energy + mu / radius);
            if (!(square > 0))
            {
                return double.NaN;
            }

            double cosine = angularMomentum / (radius * System.Math.Sqrt(square));
            return cosine > 1.0 ? double.NaN : -System.Math.Acos(System.Math.Max(-1.0, cosine));
        }
    }
}
