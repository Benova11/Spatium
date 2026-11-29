using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Spatium.Company.Flight;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Sheets;

namespace Spatium.Gameplay.Company.Proving
{
    /// <summary>
    /// The vehicle of a company sheet (S8 T1): built by the simulation's sheet builder with its structure drawn for the payload the hall
    /// estimates it carries to the reference destination (low orbit — its heaviest job), so the vehicle the estimate describes is the
    /// vehicle a proof flies, whatever the destination. Pure: the same sheet gives the same vehicle; answers are remembered.
    /// </summary>
    public interface ISheetDesigns
    {
        /// <summary>False with <paramref name="problem"/> in plain words when the parts cannot build the sheet.</summary>
        bool TryDraw(FlightSheet sheet, out SheetVehicle vehicle, out string problem);
    }

    public sealed class SheetDesigns : ISheetDesigns
    {
        /// <summary>Builds of the draw: from the minimum payload, then twice for the payload the last one is estimated to carry (it settles within a per cent).</summary>
        const int Draws = 3;

        /// <summary>Vehicles remembered at most (a chief engineer's sweep is thousands of sheets); the memory is emptied when it is full.</summary>
        const int Remembered = 4096;

        readonly ISheetMapping _mapping;
        readonly ISheetVehicleBuilder _builder;
        readonly ISheetEstimate _estimate;
        readonly ILaunchSite _site;
        readonly Dictionary<string, Drawn> _drawn = new Dictionary<string, Drawn>();

        public SheetDesigns(ISheetMapping mapping, ISheetVehicleBuilder builder, ISheetEstimate estimate, ILaunchSite site)
        {
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _builder = builder ?? throw new ArgumentNullException(nameof(builder));
            _estimate = estimate ?? throw new ArgumentNullException(nameof(estimate));
            _site = site ?? throw new ArgumentNullException(nameof(site));
        }

        sealed class Drawn
        {
            public SheetVehicle Vehicle;
            public string Problem;
        }

        public bool TryDraw(FlightSheet sheet, out SheetVehicle vehicle, out string problem)
        {
            string key = Key(sheet);
            Drawn drawn;
            lock (_drawn)
            {
                _drawn.TryGetValue(key, out drawn);
            }

            if (drawn == null)
            {
                drawn = Draw(sheet);
                lock (_drawn)
                {
                    if (_drawn.Count >= Remembered)
                    {
                        _drawn.Clear();
                    }

                    _drawn[key] = drawn;
                }
            }

            vehicle = drawn.Vehicle;
            problem = drawn.Problem;
            return vehicle != null;
        }

        Drawn Draw(FlightSheet sheet)
        {
            double payload = _mapping.Settings.MinimumDrawnPayload;
            SheetVehicle vehicle = null;
            for (int i = 0; i < Draws; i++)
            {
                // Gate-4 S1: a sheet the table cannot map (an engine the parts lack) is a problem in plain words, like one the builder refuses.
                if (!_mapping.TryToRocketSheet(sheet, payload, out RocketSheet rocket, out string problem) || !_builder.TryBuild(rocket, out vehicle, out problem))
                {
                    return new Drawn { Problem = problem };
                }

                if (i < Draws - 1)
                {
                    payload = System.Math.Max(_mapping.Settings.MinimumDrawnPayload, _estimate.Estimate(vehicle.Mass, _mapping.Reference.Target, _site).Payload);
                }
            }

            return new Drawn { Vehicle = vehicle };
        }

        static string Key(FlightSheet sheet)
        {
            var text = new StringBuilder(sheet.FairingId);
            foreach (StageSheet s in sheet.Stages)
            {
                text.Append('|').Append(s.EngineId).Append('*').Append(s.EngineCount.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(s.TankSteps.ToString(CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }
    }

    /// <summary>
    /// The company's instant estimate from the simulation's hall estimate (<see cref="ISheetEstimate"/> — no flight): speed to spare is
    /// the estimate's reserve over the reserve it asks for, less what the destination needs beyond its orbit; the reserve share is that
    /// speed as propellant of the last stage; payloads are found on the same sum by bisection, the vehicle's structure as drawn
    /// (<see cref="ISheetDesigns"/>). A sheet the parts cannot build carries nothing and does not lift off. Pure and deterministic.
    /// </summary>
    public sealed class SheetFlightEstimator : IFlightEstimator
    {
        /// <summary>Bisection steps of a payload search (fixed: deterministic; 2⁻⁴⁰ of the bracket is under a gram).</summary>
        const int PayloadSteps = 40;

        /// <summary>The bracket of a payload search grows by doubling at most this many times.</summary>
        const int BracketDoublings = 40;

        readonly ISheetMapping _mapping;
        readonly ISheetDesigns _designs;
        readonly ISheetEstimate _estimate;
        readonly SheetEstimateSettings _settings;
        readonly ILaunchSite _site;
        readonly IFlightVariation _variation;

        /// <param name="settings">The hall estimate's own settings (their home; the reserve it asks for is read from them, not copied).</param>
        public SheetFlightEstimator(ISheetMapping mapping, ISheetDesigns designs, ISheetEstimate estimate, SheetEstimateSettings settings, ILaunchSite site,
            IFlightVariation variation)
        {
            _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
            _designs = designs ?? throw new ArgumentNullException(nameof(designs));
            _estimate = estimate ?? throw new ArgumentNullException(nameof(estimate));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _site = site ?? throw new ArgumentNullException(nameof(site));
            _variation = variation ?? throw new ArgumentNullException(nameof(variation));
        }

        public string ModelId => _mapping.ModelId;

        public bool Proves(string destinationId) => _mapping.Destination(destinationId).Proven;

        public string BuildProblem(FlightSheet sheet) => _designs.TryDraw(sheet, out _, out string problem) ? string.Empty : problem;

        public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg)
        {
            FlightDestination destination = _mapping.Destination(destinationId);
            return _designs.TryDraw(sheet, out SheetVehicle vehicle, out _) ? At(vehicle, destination, payloadKg) : Unbuildable();
        }

        public double MaxPayloadKg(FlightSheet sheet, string destinationId) => PayloadWithMarginKg(sheet, destinationId, 0);

        public double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs)
        {
            FlightDestination destination = _mapping.Destination(destinationId);
            if (!_designs.TryDraw(sheet, out SheetVehicle vehicle, out _))
            {
                return 0;
            }

            bool Carries(double payload)
            {
                FlightEstimate e = At(vehicle, destination, payload);
                return e.ClearsLiftoffFloor && e.SpeedToSpareMs >= speedToSpareMs;
            }

            if (!Carries(0))
            {
                return 0;
            }

            double low = 0, high = System.Math.Max(1.0, vehicle.DesignPayload);
            for (int i = 0; i < BracketDoublings && Carries(high); i++)
            {
                low = high;
                high *= 2;
            }

            for (int i = 0; i < PayloadSteps; i++)
            {
                double mid = 0.5 * (low + high);
                if (Carries(mid)) low = mid; else high = mid;
            }

            return low;
        }

        public double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double neededSpeedToSpareMs) =>
            _variation.ShortfallChance(Estimate(sheet, destinationId, payloadKg).SpeedToSpareMs - neededSpeedToSpareMs);

        FlightEstimate At(SheetVehicle vehicle, FlightDestination destination, double payloadKg)
        {
            SheetMassStatement mass = vehicle.Mass.WithPayload(System.Math.Max(0, payloadKg));
            SheetEstimateResult r = _estimate.Estimate(mass, destination.Target, _site);
            if (r.Verdict == SheetVerdict.OrbitNotReachable || r.Stages.Count == 0)
            {
                return Unbuildable();
            }

            double speed = r.Reserve - _settings.Reserve - destination.DeltaVBeyondOrbit;
            int last = r.Stages.Count - 1;
            SheetStageMass stage = mass.Stages[last];
            // The speed as propellant of the last stage: what is left over (or missing) at its burnout mass, by the rocket equation.
            double exhaust = PhysicalConstants.StandardGravity * stage.VacuumIsp;
            double share = exhaust > 0 && stage.Propellant > 0 ? r.Stages[last].BurnoutMass * (System.Math.Exp(speed / exhaust) - 1) / stage.Propellant : 0;
            int upper = r.WeakestUpperStage >= 0 ? r.WeakestUpperStage : last;
            return new FlightEstimate(speed, share, r.LiftOffThrustToWeight, _mapping.Settings.LiftoffFloor, r.Stages[upper].ThrustToWeight);
        }

        /// <summary>A sheet the parts cannot build, or an orbit the site does not reach: nothing to spare at any payload, and it does not lift off.</summary>
        FlightEstimate Unbuildable() => new FlightEstimate(double.NegativeInfinity, double.NegativeInfinity, 0, _mapping.Settings.LiftoffFloor, 0);
    }
}
