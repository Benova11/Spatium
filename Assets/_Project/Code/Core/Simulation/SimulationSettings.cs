using System;
using System.Collections.Generic;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// The loop's tunables (one home per number). The engine side maps a settings asset into this; <see cref="Default"/>
    /// holds the design values. The warp ladders are what the HUD steps through; the highest physics rate is the cap
    /// while any vehicle is off rails, the highest rails rate the cap overall.
    /// </summary>
    public sealed class SimulationSettings
    {
        readonly double[] _physicsWarpRates;
        readonly double[] _railsWarpRates;

        /// <param name="fixedStep">The fixed integration step, s.</param>
        /// <param name="maxStepsPerFrame">The most steps (or rails jumps) one frame may take.</param>
        /// <param name="physicsWarpRates">Rates allowed off rails, ascending, starting at 1.</param>
        /// <param name="railsWarpRates">Further rates allowed only when everything is on rails, ascending, above the physics rates.</param>
        public SimulationSettings(double fixedStep, int maxStepsPerFrame, IReadOnlyList<double> physicsWarpRates, IReadOnlyList<double> railsWarpRates)
        {
            if (fixedStep <= 0) throw new ArgumentOutOfRangeException(nameof(fixedStep));
            if (maxStepsPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxStepsPerFrame));
            _physicsWarpRates = Ascending(physicsWarpRates, 0.0, nameof(physicsWarpRates));
            if (_physicsWarpRates[0] != 1.0) throw new ArgumentException("The physics ladder starts at 1.", nameof(physicsWarpRates));
            _railsWarpRates = railsWarpRates == null || railsWarpRates.Count == 0
                ? Array.Empty<double>()
                : Ascending(railsWarpRates, _physicsWarpRates[_physicsWarpRates.Length - 1], nameof(railsWarpRates));
            FixedStep = fixedStep;
            MaxStepsPerFrame = maxStepsPerFrame;
            MaxPhysicsWarpRate = _physicsWarpRates[_physicsWarpRates.Length - 1];
            MaxWarpRate = _railsWarpRates.Length > 0 ? _railsWarpRates[_railsWarpRates.Length - 1] : MaxPhysicsWarpRate;
        }

        /// <summary>
        /// The design values: 0.02 s step, 12 steps per frame, physics warp 1, 2, 4 and rails warp 10, 50, 100, 1 000,
        /// 10 000, 100 000, 1 000 000.
        /// </summary>
        public static SimulationSettings Default => new SimulationSettings(
            0.02, 12, new[] { 1.0, 2.0, 4.0 }, new[] { 10.0, 50.0, 100.0, 1000.0, 10000.0, 100000.0, 1000000.0 });

        /// <summary>The fixed integration step, s.</summary>
        public double FixedStep { get; }

        /// <summary>The most fixed steps (or rails jumps) one frame may take; time beyond it is dropped, never queued.</summary>
        public int MaxStepsPerFrame { get; }

        /// <summary>The physics-warp ladder (more fixed steps per frame), ascending from 1.</summary>
        public IReadOnlyList<double> PhysicsWarpRates => _physicsWarpRates;

        /// <summary>The rails-warp ladder (analytic jumps; only when everything is on rails), ascending.</summary>
        public IReadOnlyList<double> RailsWarpRates => _railsWarpRates;

        /// <summary>The highest warp rate while any vehicle is off rails (the top of the physics ladder).</summary>
        public double MaxPhysicsWarpRate { get; }

        /// <summary>The highest warp rate the clock accepts at all (the top of the rails ladder).</summary>
        public double MaxWarpRate { get; }

        static double[] Ascending(IReadOnlyList<double> rates, double floor, string name)
        {
            if (rates == null || rates.Count == 0) throw new ArgumentException("A warp ladder needs at least one rate.", name);
            var copy = new double[rates.Count];
            double previous = floor;
            for (int i = 0; i < copy.Length; i++)
            {
                double rate = rates[i];
                if (!(rate > previous)) throw new ArgumentException("Warp rates must be finite and ascending.", name);
                if (double.IsInfinity(rate)) throw new ArgumentException("Warp rates must be finite.", name);
                copy[i] = rate;
                previous = rate;
            }

            return copy;
        }
    }
}
