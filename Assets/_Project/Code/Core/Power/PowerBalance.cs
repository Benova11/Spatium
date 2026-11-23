namespace Spatium.Core.Power
{
    /// <summary>
    /// A vehicle's electrical balance at one instant (<see cref="IPowerModel"/>): the bank (energy, capacity, charge limit), what the
    /// wings give and what the loads draw, W, and the wings' situation. Constant over a segment.
    /// </summary>
    public readonly struct PowerBalance
    {
        public PowerBalance(double energy, double capacity, double maxCharge, double generation, double load, int wings, int wingsDeployed,
            double wingsAtRest, double bestSine, double wingsRated)
        {
            Energy = energy;
            Capacity = capacity;
            MaxCharge = maxCharge;
            Generation = generation;
            Load = load;
            Wings = wings;
            WingsDeployed = wingsDeployed;
            WingsAtRest = wingsAtRest;
            BestSine = bestSine;
            WingsRated = wingsRated;
        }

        /// <summary>Stored energy, J.</summary>
        public double Energy { get; }

        /// <summary>Capacity, J (0: the vehicle has no power model).</summary>
        public double Capacity { get; }

        /// <summary>The bank's largest charge rate, W.</summary>
        public double MaxCharge { get; }

        /// <summary>Solar generation now, W.</summary>
        public double Generation { get; }

        /// <summary>Load now, W (0 with the bus dead).</summary>
        public double Load { get; }

        public int Wings { get; }

        public int WingsDeployed { get; }

        /// <summary>Seconds until every moving wing is at rest (0 when none moves).</summary>
        public double WingsAtRest { get; }

        /// <summary>The largest |sin ψ| of a deployed wing (0 with none).</summary>
        public double BestSine { get; }

        /// <summary>What every wing gives at ψ = 90° at the flux now, W (the read-outs' "of 4.16 kW").</summary>
        public double WingsRated { get; }

        public bool HasModel => Capacity > 0;

        public double StateOfCharge => Capacity > 0 ? Energy / Capacity : 0;

        public double Net => Generation - Load;

        /// <summary>The one rule for "wings edge-on": sunlit, wings out, the load above their output, the best sin ψ under <paramref name="edgeOnSine"/>.</summary>
        public bool EdgeOn(bool sunlit, double edgeOnSine) => sunlit && WingsDeployed > 0 && Generation < Load && BestSine < edgeOnSine;

        /// <summary>
        /// The one rule for why this balance would kill the bus (the dead bus's cause, and the read-out's for the caution before it, UX §5.2): no
        /// wings at all (the battery alone), none deployed (stowed), no output or under the edge-on sine (edge-on), else the load above generation.
        /// </summary>
        public Vehicles.PowerShortfall Shortfall(double edgeOnSine) =>
            Wings == 0 ? Vehicles.PowerShortfall.BatteryAlone
            : WingsDeployed == 0 ? Vehicles.PowerShortfall.WingsStowed
            : Generation <= 0 || BestSine < edgeOnSine ? Vehicles.PowerShortfall.WingsEdgeOn
            : Vehicles.PowerShortfall.LoadAboveGeneration;
    }
}
