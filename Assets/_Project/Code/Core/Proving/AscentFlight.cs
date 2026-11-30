using System;
using System.Threading;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;

namespace Spatium.Core.Proving
{
    /// <summary>One headless ascent to fly (immutable): the vehicle, the pad, the program and, optionally, an engine lost on the way.</summary>
    public sealed class AscentFlight
    {
        /// <summary>A flight's time limit from lift-off when none is given, s (an ascent to low orbit takes 300–450 s).</summary>
        public const double DefaultTimeLimit = 3000.0;

        public AscentFlight(FlightVehicle vehicle, ILaunchSite site, AscentParameters program, EngineOutPlan engineOut, double timeLimit = DefaultTimeLimit,
            PropulsionLossPlan propulsionLoss = default)
        {
            PropulsionLoss = propulsionLoss;
            Vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
            Site = site ?? throw new ArgumentNullException(nameof(site));
            Program = program ?? throw new ArgumentNullException(nameof(program));
            if (!(timeLimit > 0)) throw new ArgumentOutOfRangeException(nameof(timeLimit));
            EngineOut = engineOut;
            TimeLimit = timeLimit;
        }

        public FlightVehicle Vehicle { get; }
        public ILaunchSite Site { get; }
        public AscentParameters Program { get; }
        public EngineOutPlan EngineOut { get; }

        /// <summary>When the flight loses every running engine (a company flight's drawn failure); never by default.</summary>
        public PropulsionLossPlan PropulsionLoss { get; }

        /// <summary>The flight ends undecided this long after the program engaged, s.</summary>
        public double TimeLimit { get; }
    }

    /// <summary>
    /// When an ascent loses an engine (immutable): one engine of the stage burning at lift-off — the first engine part the blueprint's first
    /// stage lists — is shut down (<see cref="Propulsion.IEngineShutdown"/>) <see cref="AfterLiftOff"/> s after lift-off. <see cref="None"/>: never.
    /// </summary>
    public readonly struct EngineOutPlan
    {
        public EngineOutPlan(double afterLiftOff)
        {
            if (!(afterLiftOff >= 0)) throw new ArgumentOutOfRangeException(nameof(afterLiftOff));
            AfterLiftOff = afterLiftOff;
        }

        /// <summary>No engine is lost.</summary>
        public static EngineOutPlan None => new EngineOutPlan(double.PositiveInfinity);

        /// <summary>From lift-off, s (+∞: never).</summary>
        public double AfterLiftOff { get; }
    }

    /// <summary>
    /// When an ascent loses its propulsion (immutable; S8 T6: a company flight whose draw says a part fails): every engine running
    /// <see cref="AfterLiftOff"/> s after lift-off is shut down as a flame-out stops it (<see cref="Propulsion.IEngineShutdown"/>) and never
    /// relights. Engines not lit yet are untouched — a later stage still fires. The default value: never.
    /// </summary>
    public readonly struct PropulsionLossPlan
    {
        readonly double _afterLiftOff;
        readonly bool _planned;

        public PropulsionLossPlan(double afterLiftOff)
        {
            if (!(afterLiftOff >= 0)) throw new ArgumentOutOfRangeException(nameof(afterLiftOff));
            _afterLiftOff = afterLiftOff;
            _planned = true;
        }

        /// <summary>No engine is lost.</summary>
        public static PropulsionLossPlan None => default;

        public bool Planned => _planned;

        /// <summary>From lift-off, s (+∞: never).</summary>
        public double AfterLiftOff => _planned ? _afterLiftOff : double.PositiveInfinity;
    }

    /// <summary>Flies one ascent headlessly in a fresh world and says how it went. Safe to call from several threads at once (each flight its own world).</summary>
    public interface IAscentRunner
    {
        /// <summary>Flies <paramref name="flight"/> to cut-off (or its end); throws <see cref="OperationCanceledException"/> when cancelled.</summary>
        AscentOutcome Fly(AscentFlight flight, CancellationToken cancellation);
    }
}
