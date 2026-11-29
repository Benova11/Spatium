using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Support.Sheets;
using Spatium.Tests.EditMode.Sim;

namespace Spatium.Tests.EditMode.Core.Proving
{
    /// <summary>
    /// The trim searched from the seed outwards (S8 T1), on a made-up landscape instead of flights: where the Δv left has one peak along
    /// the kicks of each row, the narrowed search climbs every row to its peak and picks the program the whole grid picks, in fewer
    /// flights; where nothing reaches the orbit it flies the whole grid before it refuses.
    /// </summary>
    public sealed class AscentTrimSearchTests
    {
        /// <summary>No flight: the Δv left is 400 m/s at the row's best kick and falls by 12 m/s per degree squared away from it (short below 0).</summary>
        sealed class Landscape : IAscentRunner
        {
            readonly Func<double, double, double> _bestKickDegrees;
            readonly double _peak;
            int _flights;

            public Landscape(Func<double, double, double> bestKickDegrees, double peak)
            {
                _bestKickDegrees = bestKickDegrees;
                _peak = peak;
            }

            public int Flights => _flights;

            public AscentOutcome Fly(AscentFlight flight, CancellationToken cancellation)
            {
                Interlocked.Increment(ref _flights);
                double kick = flight.Program.PitchKick * MathD.RadiansToDegrees;
                double off = kick - _bestKickDegrees(flight.Program.PitchOverSpeed, flight.Program.MaxDynamicPressure);
                double left = _peak - 12 * off * off;
                return new AscentOutcome(left > 0 ? AscentOutcomeKind.ReachedOrbit : AscentOutcomeKind.FellShort, "made up", 200e3, 200e3, 0.5, System.Math.Max(0, left),
                    System.Math.Max(0, -left), 0, 0, 0, string.Empty, null, default, 0, 400, null, -1, default);
            }
        }

        static AscentTrimResult Search(Landscape landscape, AscentTrimSettings settings, List<TrimProgress> heard = null)
        {
            var trim = new AscentTrim(landscape, new PadReadout(TestSimulation.EarthFactory()), settings);
            return trim.Search(TestSheets.Build(SpikeDesigns.Get(7).Design).AsDrawn, TestVehicles.Cape, TestSheets.LowOrbit, CancellationToken.None,
                heard == null ? null : new Listener(heard));
        }

        sealed class Listener : IProgress<TrimProgress>
        {
            readonly List<TrimProgress> _heard;

            public Listener(List<TrimProgress> heard) => _heard = heard;

            public void Report(TrimProgress value) => _heard.Add(value);
        }

        // Each row's best kick is somewhere else: late pitch-overs want a larger kick, the higher max-Q limit a little more still.
        static double BestKick(double pitchOver, double maxQ) => 2 + pitchOver / 6 + (maxQ > 50000 ? 1.5 : 0);

        [Test]
        public void Searched_from_the_seed_it_picks_the_whole_grids_program_in_fewer_flights()
        {
            AscentTrimSettings whole = AscentTrimSettings.Default(AscentMission.Lv1Parameters, 4);
            var all = new Landscape(BestKick, 400);
            AscentTrimResult full = Search(all, whole);
            var some = new Landscape(BestKick, 400);
            var heard = new List<TrimProgress>();
            AscentTrimResult narrowed = Search(some, whole.SearchedFromTheSeed(2), heard);

            Assert.That(full.Flights, Is.EqualTo(79), "the seed and 3 × 2 × 13 settings");
            Assert.That(narrowed.Flies, Is.True);
            Assert.That(narrowed.Program.PitchOverSpeed, Is.EqualTo(full.Program.PitchOverSpeed));
            Assert.That(narrowed.Program.PitchKick, Is.EqualTo(full.Program.PitchKick));
            Assert.That(narrowed.Program.MaxDynamicPressure, Is.EqualTo(full.Program.MaxDynamicPressure));
            Assert.That(narrowed.Flight.ResidualDeltaV, Is.EqualTo(full.Flight.ResidualDeltaV));
            Assert.That(narrowed.Flights, Is.LessThan(60).And.EqualTo(some.Flights));

            // The progress: one report a flight, counting up, the best never getting worse, ending on the chosen flight.
            Assert.That(heard.Count, Is.EqualTo(narrowed.Flights));
            for (int i = 0; i < heard.Count; i++)
            {
                Assert.That(heard[i].Flown, Is.EqualTo(i + 1));
                Assert.That(heard[i].Total, Is.GreaterThanOrEqualTo(heard[i].Flown));
                Assert.That(heard[i].Last, Is.Not.Null);
                if (i > 0 && heard[i - 1].Best != null)
                {
                    Assert.That(heard[i].Best.ResidualDeltaV, Is.GreaterThanOrEqualTo(heard[i - 1].Best.ResidualDeltaV));
                }
            }

            Assert.That(heard[heard.Count - 1].Best.ResidualDeltaV, Is.EqualTo(narrowed.Flight.ResidualDeltaV));
            Assert.That(heard[heard.Count - 1].Working, Is.EqualTo(narrowed.Working));
        }

        [Test]
        public void When_nothing_near_the_seed_reaches_orbit_the_whole_grid_is_flown_before_it_refuses()
        {
            var nothing = new Landscape(BestKick, -50);
            AscentTrimResult refused = Search(nothing, AscentTrimSettings.Default(AscentMission.Lv1Parameters, 4).SearchedFromTheSeed(2));
            Assert.That(refused.Flies, Is.False);
            Assert.That(refused.Refusal, Is.EqualTo(TrimRefusal.NotEnoughDeltaV));
            Assert.That(refused.Flights, Is.EqualTo(79));
            Assert.That(refused.Flight.Shortfall, Is.EqualTo(50).Within(12 * 1.5 * 1.5), "the closest flight is quoted");

            // Only a corner of the grid flies (a 0.5° kick at 15 m/s): out of the seed's reach, found by the whole grid.
            var corner = new Landscape((pitchOver, maxQ) => pitchOver < 20 && maxQ < 50000 ? 0.5 : -40, 30);
            AscentTrimResult found = Search(corner, AscentTrimSettings.Default(AscentMission.Lv1Parameters, 4).SearchedFromTheSeed(1));
            Assert.That(found.Flies, Is.True);
            Assert.That(found.Program.PitchKick * MathD.RadiansToDegrees, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(found.Program.PitchOverSpeed, Is.EqualTo(15));
        }
    }
}
