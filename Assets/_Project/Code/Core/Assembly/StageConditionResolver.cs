using System.Collections.Generic;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IStageConditionResolver"/> (the rule is stated there). The ascent's pressure is tabulated once,
    /// every <see cref="Step"/> along <see cref="ReferenceAscent"/>, from the atmosphere model until it falls below
    /// <see cref="NegligiblePressure"/>; the back-pressure integral is the trapezoid rule on that table. Main thread only (the
    /// table is built on first use).
    /// </summary>
    public sealed class StageConditionResolver : IStageConditionResolver
    {
        /// <summary>The ascent table's step, s.</summary>
        public const double Step = 1.0;

        /// <summary>Below this the ascent's pressure is taken as 0 (the table ends), Pa.</summary>
        public const double NegligiblePressure = 1.0;

        /// <summary>The ascent table never runs longer than this, s (a guard for a path that never leaves the air).</summary>
        const double MaxTableTime = 600.0;

        readonly IBodyCatalog _bodies;
        readonly IAtmosphereModel _atmosphere;
        readonly AssemblySettings _settings;
        readonly ReferenceAscent _ascent;
        double[] _ascentPressure;

        public StageConditionResolver(IBodyCatalog bodies, IAtmosphereModel atmosphere, AssemblySettings settings, ReferenceAscent ascent)
        {
            _bodies = bodies;
            _atmosphere = atmosphere;
            _settings = settings;
            _ascent = ascent;
        }

        public ResolvedCondition ResolveOnPad(StageCondition condition) => Resolve(condition, StageConditionKind.Ascent);

        public ResolvedCondition ResolveInFlight(StageCondition condition) => Resolve(condition, StageConditionKind.Vacuum);

        public double PressureAfter(in ResolvedCondition condition, double time)
        {
            if (condition.EffectiveKind != StageConditionKind.Ascent)
            {
                return condition.AmbientPressure;
            }

            double[] table = AscentPressure();
            double k = time / Step;
            if (k <= 0)
            {
                return table[0];
            }

            int i = (int)k;
            return i + 1 < table.Length ? table[i] + (table[i + 1] - table[i]) * (k - i) : 0;
        }

        public double BackPressureLoss(in ResolvedCondition condition, double exitArea, double massAtIgnition, double massFlow, double burnTime)
        {
            if (!(exitArea > 0) || !(massAtIgnition > 0) || !(burnTime > 0) || massFlow < 0 || massFlow * burnTime >= massAtIgnition)
            {
                return 0;
            }

            if (condition.EffectiveKind != StageConditionKind.Ascent)
            {
                double p = condition.AmbientPressure;
                return massFlow > 0
                    ? p * exitArea / massFlow * System.Math.Log(massAtIgnition / (massAtIgnition - massFlow * burnTime))
                    : p * exitArea * burnTime / massAtIgnition;
            }

            double[] table = AscentPressure();
            double sum = 0;
            for (int i = 0; i + 1 < table.Length && i * Step < burnTime; i++)
            {
                double t0 = i * Step, t1 = System.Math.Min((i + 1) * Step, burnTime);
                double p1 = PressureAfter(condition, t1);
                sum += 0.5 * (table[i] / (massAtIgnition - massFlow * t0) + p1 / (massAtIgnition - massFlow * t1)) * (t1 - t0);
            }

            return exitArea * sum;
        }

        ResolvedCondition Resolve(StageCondition condition, StageConditionKind auto)
        {
            StageConditionKind kind = condition.Kind == StageConditionKind.Auto ? auto : condition.Kind;
            BodyId body = condition.Kind == StageConditionKind.Auto || condition.Body.IsNone ? _settings.LaunchBody : condition.Body;
            CelestialBodyDefinition definition = _bodies.Get(body);
            double gravity = definition.GravitationalParameter / (definition.Radius * definition.Radius);
            double surface = _atmosphere.At(body, 0).Pressure;
            if (kind == StageConditionKind.Ascent && !(surface > 0))
            {
                kind = StageConditionKind.Surface;
            }

            double pressure = kind == StageConditionKind.Vacuum ? 0 : surface;
            return new ResolvedCondition(condition, kind, body, pressure, gravity);
        }

        /// <summary>The launch body's pressure along the reference ascent, one value per <see cref="Step"/>, ending at negligible pressure.</summary>
        double[] AscentPressure()
        {
            if (_ascentPressure != null)
            {
                return _ascentPressure;
            }

            var table = new List<double>();
            for (double t = 0; t <= MaxTableTime; t += Step)
            {
                double p = _atmosphere.At(_settings.LaunchBody, _ascent.AltitudeAt(t)).Pressure;
                table.Add(p);
                if (p < NegligiblePressure)
                {
                    break;
                }
            }

            _ascentPressure = table.ToArray();
            return _ascentPressure;
        }
    }
}
