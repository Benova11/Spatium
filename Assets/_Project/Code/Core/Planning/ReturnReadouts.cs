using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The return's budget lines (M5 brief §J), handed in from the mission target catalogue at composition (its one home): TEI and the return
    /// corrections, m/s.
    /// </summary>
    public sealed class ReturnBudget
    {
        public ReturnBudget(double tei, double corrections, double ascent)
        {
            Tei = tei;
            Corrections = corrections;
            Ascent = ascent;
        }

        public double Tei { get; }

        /// <summary>The lunar ascent's line (from the surface to the parking orbit), m/s; 0 when the target has none.</summary>
        public double Ascent { get; }
        public double Corrections { get; }

        /// <summary>TEI + corrections, m/s.</summary>
        public double Total => Tei + Corrections;

        /// <summary>The lines of <paramref name="target"/> (its legs <c>tei</c>, <c>mcc_return</c> and <c>lunar_ascent</c>; 0 for a leg it does not have).</summary>
        public static ReturnBudget From(Assembly.MissionTargetDefinition target)
        {
            double tei = 0, corrections = 0, ascent = 0;
            foreach (Assembly.MissionLegDefinition leg in target.Legs)
            {
                tei += leg.Id == "tei" ? leg.DeltaV : 0;
                corrections += leg.Id == "mcc_return" ? leg.DeltaV : 0;
                ascent += leg.Id == "lunar_ascent" ? leg.DeltaV : 0;
            }

            return new ReturnBudget(tei, corrections, ascent);
        }
    }

    /// <summary>
    /// What the map and the node panel show for a return plan (M5 brief §B "Read-outs the map needs"; UX §7.1, §17 <c>entry_pred.*</c>):
    /// the entry read-out (γ_EI, its corridor fit, v_EI, EI time, landing point with its surface kind and time — <see cref="Entry"/>), and
    /// beside it the landing's local solar time and daylight, the return's duration from the plan's first node, the plan's Δv against the
    /// return budget lines, and the mass the entry assumes (the capsule: what no remaining separation drops). Caller-owned; SI, rad, hours.
    /// </summary>
    public sealed class ReturnReadout
    {
        public EntryPrediction Entry { get; } = new EntryPrediction();

        /// <summary>The landing's local solar time, h in [0, 24); NaN without a landing point.</summary>
        public double LandingSolarTime { get; set; } = double.NaN;

        /// <summary>The Sun's elevation at the landing point and time, rad; daylight when above 0.</summary>
        public double LandingSunElevation { get; set; } = double.NaN;

        public bool LandingInDaylight => LandingSunElevation > 0;

        /// <summary>From the plan's first node (or now) to the landing, s.</summary>
        public double ReturnDuration { get; set; } = double.NaN;

        /// <summary>Σ |Δv| of the plan's nodes, m/s, and the return's budget (TEI + corrections), m/s.</summary>
        public double PlanDeltaV { get; set; }

        public double BudgetDeltaV { get; set; }

        /// <summary>The mass that enters (what the remaining separations leave), kg.</summary>
        public double EntryMass { get; set; } = double.NaN;

        public void Clear()
        {
            Entry.Clear();
            LandingSolarTime = double.NaN;
            LandingSunElevation = double.NaN;
            ReturnDuration = double.NaN;
            PlanDeltaV = 0;
            BudgetDeltaV = 0;
            EntryMass = double.NaN;
        }
    }

    /// <summary>Reads <see cref="ReturnReadout"/> for a vehicle's predicted plan.</summary>
    public interface IReturnReadouts
    {
        /// <summary>The return read-out of <paramref name="vehicle"/> on <paramref name="plan"/> (its plan's prediction) into <paramref name="into"/>.</summary>
        void Read(VehicleId vehicle, TrajectoryPrediction plan, ReturnReadout into);
    }

    /// <summary>
    /// The reference <see cref="IReturnReadouts"/>. Local solar time = 12 h + (λ − λ_subsolar)/15° with the subsolar point the Sun's
    /// direction (the catalog's root, from the ephemeris) in the body-fixed frame at the landing time; the Sun's elevation asin(û·ŝ).
    /// The entry mass from the stage stack's drop activations (parts no remaining activation drops).
    /// </summary>
    public sealed class ReturnReadouts : IReturnReadouts
    {
        readonly UniverseState _universe;
        readonly IEntryPredictor _entry;
        readonly IEphemeris _ephemeris;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly IEntryMass _mass;
        readonly ReturnBudget _budget;

        public ReturnReadouts(UniverseState universe, IEntryPredictor entry, IEphemeris ephemeris, IBodyFrames frames, IBodyCatalog bodies,
            IEntryMass mass, ReturnBudget budget)
        {
            _universe = universe;
            _entry = entry;
            _ephemeris = ephemeris;
            _frames = frames;
            _bodies = bodies;
            _mass = mass;
            _budget = budget;
        }

        public void Read(VehicleId vehicle, TrajectoryPrediction plan, ReturnReadout into)
        {
            into.Clear();
            _entry.Predict(plan, into.Entry);
            into.BudgetDeltaV = _budget.Total;
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                return;
            }

            double start = _universe.Time;
            FlightPlan flightPlan = state.FlightPlan;
            for (int i = 0; i < flightPlan.Count; i++)
            {
                into.PlanDeltaV += flightPlan.Nodes[i].DeltaVMagnitude;
                start = i == 0 ? System.Math.Max(start, flightPlan.Nodes[i].Time) : start;
            }

            into.EntryMass = _mass.Of(state);
            EntryPrediction entry = into.Entry;
            if (!entry.HasEntry || !entry.HasLandingPoint)
            {
                return;
            }

            into.ReturnDuration = entry.LandingTime - start;
            BodyId body = entry.Body;
            CelestialBodyDefinition definition = _bodies.Get(body);
            Vector3d sun = -_ephemeris.StateRelativeTo(body, _bodies.Root, entry.LandingTime).Position.Normalized;
            GeodeticCoordinate subsolar = _frames.ToGeodetic(body, sun * definition.Radius, entry.LandingTime);
            double hourAngle = MathD.WrapPi(entry.LandingPoint.Longitude - subsolar.Longitude);
            into.LandingSolarTime = (12.0 + hourAngle / MathD.TwoPi * 24.0 + 24.0) % 24.0;
            Vector3d up = _frames.SurfacePosition(body, new GeodeticCoordinate(entry.LandingPoint.Latitude, entry.LandingPoint.Longitude, 0), entry.LandingTime)
                .Normalized;
            into.LandingSunElevation = System.Math.Asin(MathD.Clamp(Vector3d.Dot(up, sun), -1, 1));
        }
    }
}

namespace Spatium.Core.Planning
{
    /// <summary>The mass that enters: what no remaining separation drops (the capsule), kg — the entry read-out's assumption.</summary>
    public interface IEntryMass
    {
        double Of(VehicleState vehicle);
    }

    /// <summary>The reference <see cref="IEntryMass"/>: the stage stack's drop activations; dry mass plus tank contents of the parts never dropped.</summary>
    public sealed class EntryMass : IEntryMass
    {
        readonly IStageStack _stages;
        readonly IPartCatalog _parts;
        int[] _drops = new int[64];

        public EntryMass(IStageStack stages, IPartCatalog parts)
        {
            _stages = stages;
            _parts = parts;
        }

        public double Of(VehicleState vehicle)
        {
            if (_drops.Length < vehicle.Parts.Count)
            {
                _drops = new int[System.Math.Max(vehicle.Parts.Count, 2 * _drops.Length)];
            }

            _stages.DropActivations(vehicle, _drops);
            double mass = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_drops[i] != int.MaxValue)
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                mass += _parts.Get(part.DefinitionId).DryMass;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    mass += part.Modules[m] is TankModuleState tank ? tank.Amount : 0.0;
                }
            }

            return mass;
        }
    }
}
