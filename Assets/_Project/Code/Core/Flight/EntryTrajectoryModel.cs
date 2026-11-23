using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;

namespace Spatium.Core.Flight
{
    /// <summary>Where the entry predictor starts: radius (m), air-relative speed (m/s) and flight-path angle (rad) about <see cref="Body"/>.</summary>
    public readonly struct EntryModelState
    {
        public EntryModelState(BodyId body, double radius, double speed, double flightPathAngle, double latitude, double heading)
        {
            Latitude = latitude;
            Heading = heading;
            Body = body;
            Radius = radius;
            Speed = speed;
            FlightPathAngle = flightPathAngle;
        }

        public BodyId Body { get; }
        public double Radius { get; }
        public double Speed { get; }
        public double FlightPathAngle { get; }

        /// <summary>The latitude (rad) and the air-relative heading (rad, clockwise from north) — the planet's rotation enters through them.</summary>
        public double Latitude { get; }

        public double Heading { get; }
    }

    /// <summary>
    /// The vehicle and bank profile a prediction flies: β = m/(C_D·A) (kg/m²), L/D, and σ(e) = σ₀ + (σ_f − σ₀)(e − e₀)/(e_f − e₀) in the
    /// energy e = μ/r − V²/2, σ_f at the final speed, then <see cref="FinalBank"/> held below it (rad).
    /// </summary>
    public readonly struct EntryModelVehicle
    {
        public EntryModelVehicle(double ballisticCoefficient, double liftToDrag, double initialBank, double profileEndBank, double finalBank)
        {
            BallisticCoefficient = ballisticCoefficient;
            LiftToDrag = liftToDrag;
            InitialBank = initialBank;
            ProfileEndBank = profileEndBank;
            FinalBank = finalBank;
        }

        public double BallisticCoefficient { get; }
        public double LiftToDrag { get; }
        public double InitialBank { get; }
        public double ProfileEndBank { get; }
        public double FinalBank { get; }
    }

    /// <summary>
    /// A prediction's outcome: the ground range flown (m, an exit's penalty added), the peak sensed acceleration (m/s²), whether it left the air
    /// — and where it left (S5 T8, the skip cue): the air-relative speed (m/s) and flight-path angle (rad) at the interface and the time flown to it (s).
    /// </summary>
    public readonly struct EntryModelResult
    {
        public EntryModelResult(double range, double peakAcceleration, bool exited, int steps, double exitSpeed = double.NaN, double exitFlightPathAngle = double.NaN,
            double duration = double.NaN, double exitLatitude = double.NaN, double exitHeading = double.NaN)
        {
            ExitLatitude = exitLatitude;
            ExitHeading = exitHeading;
            Range = range;
            PeakAcceleration = peakAcceleration;
            Exited = exited;
            Steps = steps;
            ExitSpeed = exitSpeed;
            ExitFlightPathAngle = exitFlightPathAngle;
            Duration = duration;
        }

        /// <summary>The speed at the exit through the interface, m/s; NaN without an exit.</summary>
        public double ExitSpeed { get; }

        /// <summary>The flight-path angle at the exit, rad; NaN without an exit.</summary>
        public double ExitFlightPathAngle { get; }

        /// <summary>The time the prediction flew, s.</summary>
        public double Duration { get; }

        /// <summary>The exit's latitude and air-relative heading (clockwise from north), rad; NaN without an exit.</summary>
        public double ExitLatitude { get; }

        public double ExitHeading { get; }

        public double Range { get; }
        public double PeakAcceleration { get; }
        public bool Exited { get; }

        /// <summary>RK4 steps taken (the cost).</summary>
        public int Steps { get; }
    }

    /// <summary>The entry predictor's dynamics (M5 brief §D "Predictor"): a planar point mass over the body's atmosphere.</summary>
    public interface IEntryTrajectoryModel
    {
        /// <summary>Flies <paramref name="vehicle"/> from <paramref name="start"/> to the end altitude (or an exit, or the step bound).</summary>
        EntryModelResult Predict(in EntryModelState start, in EntryModelVehicle vehicle);
    }

    /// <summary>
    /// The reference <see cref="IEntryTrajectoryModel"/>: the point-mass equations over a spherical rotating body in the air-relative
    /// (r, V, γ, s, φ, ψ) of Lu 2014 (Coriolis and centrifugal terms included: at 11 km/s 2ΩV ≈ 0.16 g, as large as the lift in the
    /// loft, and without them the prediction runs short and the guidance chases it), the lift's lateral component left out; D = ρV²/(2β),
    /// L = (L/D)·D, g = μ/r², ρ from the body's atmosphere model. RK4 at <see cref="EntryGuidanceSettings.PredictorStep"/>, at most
    /// <see cref="EntryGuidanceSettings.MaxPredictorSteps"/>; ends at <see cref="EntryGuidanceSettings.EndAltitude"/>, or on climbing out
    /// through the interface (range + <see cref="EntryGuidanceSettings.ExitPenalty"/>). Deterministic, allocation-free.
    /// </summary>
    public sealed class EntryTrajectoryModel : IEntryTrajectoryModel
    {
        readonly IBodyCatalog _bodies;
        readonly IAtmosphereModel _atmosphere;
        readonly EntryGuidanceSettings _settings;

        public EntryTrajectoryModel(IBodyCatalog bodies, IAtmosphereModel atmosphere, EntryGuidanceSettings settings)
        {
            _bodies = bodies;
            _atmosphere = atmosphere;
            _settings = settings;
        }

        struct State
        {
            public double R, V, Gamma, S, Latitude, Heading;
        }

        public EntryModelResult Predict(in EntryModelState start, in EntryModelVehicle vehicle)
        {
            CelestialBodyDefinition body = _bodies.Get(start.Body);
            double mu = body.GravitationalParameter, radius = body.Radius;
            double omega = body.SiderealRotationPeriod > 0 ? Math.MathD.TwoPi / body.SiderealRotationPeriod : 0.0;
            double interfaceRadius = radius + (body.Atmosphere.Entry.Exists ? body.Atmosphere.Entry.InterfaceAltitude : body.Atmosphere.Height);
            double startEnergy = mu / start.Radius - 0.5 * start.Speed * start.Speed;
            double finalEnergy = mu / radius - 0.5 * _settings.FinalSpeed * _settings.FinalSpeed;
            var x = new State { R = start.Radius, V = start.Speed, Gamma = start.FlightPathAngle, S = 0, Latitude = start.Latitude, Heading = start.Heading };
            var p = new Planet(start.Body, mu, radius, omega);
            double dt = _settings.PredictorStep, peak = 0;
            int steps = 0;
            for (; steps < _settings.MaxPredictorSteps; steps++)
            {
                double bank = Bank(in vehicle, x.R, x.V, mu, startEnergy, finalEnergy);
                State k1 = Rates(in x, bank, in vehicle, in p, out double a1);
                peak = System.Math.Max(peak, a1);
                State k2 = Rates(Add(in x, in k1, 0.5 * dt), bank, in vehicle, in p, out _);
                State k3 = Rates(Add(in x, in k2, 0.5 * dt), bank, in vehicle, in p, out _);
                State k4 = Rates(Add(in x, in k3, dt), bank, in vehicle, in p, out _);
                x.R += dt / 6 * (k1.R + 2 * k2.R + 2 * k3.R + k4.R);
                x.V += dt / 6 * (k1.V + 2 * k2.V + 2 * k3.V + k4.V);
                x.Gamma += dt / 6 * (k1.Gamma + 2 * k2.Gamma + 2 * k3.Gamma + k4.Gamma);
                x.S += dt / 6 * (k1.S + 2 * k2.S + 2 * k3.S + k4.S);
                x.Latitude += dt / 6 * (k1.Latitude + 2 * k2.Latitude + 2 * k3.Latitude + k4.Latitude);
                x.Heading += dt / 6 * (k1.Heading + 2 * k2.Heading + 2 * k3.Heading + k4.Heading);
                if (x.R - radius <= _settings.EndAltitude || !(x.V > 1.0))
                {
                    return new EntryModelResult(x.S, peak, false, steps + 1);
                }

                if (x.R > interfaceRadius && x.Gamma > 0)
                {
                    return new EntryModelResult(x.S + _settings.ExitPenalty, peak, true, steps + 1, x.V, x.Gamma, (steps + 1) * dt, x.Latitude, x.Heading);
                }
            }

            return new EntryModelResult(x.S, peak, false, steps);
        }

        readonly struct Planet
        {
            public Planet(BodyId body, double mu, double radius, double omega)
            {
                Body = body;
                Mu = mu;
                Radius = radius;
                Omega = omega;
            }

            public BodyId Body { get; }
            public double Mu { get; }
            public double Radius { get; }
            public double Omega { get; }
        }

        double Bank(in EntryModelVehicle vehicle, double r, double v, double mu, double startEnergy, double finalEnergy)
        {
            if (v <= _settings.FinalSpeed)
            {
                return vehicle.FinalBank;
            }

            double e = mu / r - 0.5 * v * v;
            double f = finalEnergy > startEnergy ? Math.MathD.Clamp((e - startEnergy) / (finalEnergy - startEnergy), 0.0, 1.0) : 1.0;
            return vehicle.InitialBank + (vehicle.ProfileEndBank - vehicle.InitialBank) * f;
        }

        /// <summary>
        /// The rates over the rotating planet (Lu 2014 eqs. 1–6, heading ψ clockwise from north, the lift's lateral term left out — the bank's
        /// side changes at the reversals): ṙ = V sin γ; V̇ = −D − g sin γ + Ω²r cos φ (sin γ cos φ − cos γ sin φ cos ψ);
        /// Vγ̇ = L cos σ + (V²/r − g) cos γ + 2ΩV cos φ sin ψ + Ω²r cos φ (cos γ cos φ + sin γ cos ψ sin φ); ṡ = V cos γ·R/r;
        /// φ̇ = V cos γ cos ψ / r; ψ̇ = (V/r) cos γ sin ψ tan φ − 2Ω(tan γ cos φ cos ψ − sin φ) + Ω²r sin φ cos φ sin ψ /(V cos γ).
        /// </summary>
        State Rates(in State x, double bank, in EntryModelVehicle vehicle, in Planet p, out double sensed)
        {
            double density = _atmosphere.At(p.Body, x.R - p.Radius).Density;
            double drag = density * x.V * x.V / (2.0 * vehicle.BallisticCoefficient);
            double lift = vehicle.LiftToDrag * drag;
            double g = p.Mu / (x.R * x.R), w = p.Omega;
            double sinG = System.Math.Sin(x.Gamma), cosG = System.Math.Cos(x.Gamma);
            double sinF = System.Math.Sin(x.Latitude), cosF = System.Math.Cos(x.Latitude);
            double sinP = System.Math.Sin(x.Heading), cosP = System.Math.Cos(x.Heading);
            sensed = System.Math.Sqrt(drag * drag + lift * lift);
            return new State
            {
                R = x.V * sinG,
                V = -drag - g * sinG + w * w * x.R * cosF * (sinG * cosF - cosG * sinF * cosP),
                Gamma = (lift * System.Math.Cos(bank) + (x.V * x.V / x.R - g) * cosG + 2 * w * x.V * cosF * sinP
                         + w * w * x.R * cosF * (cosG * cosF + sinG * cosP * sinF)) / x.V,
                S = x.V * cosG * p.Radius / x.R,
                Latitude = x.V * cosG * cosP / x.R,
                Heading = x.V / x.R * cosG * sinP * System.Math.Tan(x.Latitude) - 2 * w * (System.Math.Tan(x.Gamma) * cosF * cosP - sinF)
                          + w * w * x.R * sinF * cosF * sinP / (x.V * cosG),
            };
        }

        static State Add(in State x, in State k, double h) => new State
        {
            R = x.R + h * k.R, V = x.V + h * k.V, Gamma = x.Gamma + h * k.Gamma, S = x.S + h * k.S, Latitude = x.Latitude + h * k.Latitude,
            Heading = x.Heading + h * k.Heading,
        };
    }
}
