using Spatium.Core.Bodies;

namespace Spatium.Core.Thermal
{
    /// <summary>The stagnation-point heat flux at one point of a flight, W/m²: convective (cold wall), radiative and their total.</summary>
    public readonly struct StagnationFlux
    {
        public StagnationFlux(double convective, double radiative)
        {
            Convective = convective;
            Radiative = radiative;
        }

        /// <summary>Convective (cold wall, Sutton–Graves), W/m².</summary>
        public double Convective { get; }

        /// <summary>Radiative (the shock layer's; Tauber–Sutton × the settings' factor), W/m².</summary>
        public double Radiative { get; }

        /// <summary>The total, W/m².</summary>
        public double Total => Convective + Radiative;
    }

    /// <summary>
    /// The one home of the stagnation-point heating (M5 brief §E; S5 T9): what heats a nose of a given radius in a body's air at a given
    /// density and air-relative speed. The thermal phase and the read-outs use it; nothing else evaluates a heating correlation.
    /// </summary>
    public interface IStagnationHeating
    {
        /// <summary>True when <paramref name="body"/>'s air heats (its atmosphere carries a Sutton–Graves constant).</summary>
        bool Heats(BodyId body);

        /// <summary>The stagnation flux on a nose of radius <paramref name="noseRadius"/> (m) at <paramref name="density"/> (kg/m³) and <paramref name="speed"/> (m/s).</summary>
        StagnationFlux At(BodyId body, double density, double noseRadius, double speed);
    }

    /// <summary>
    /// The reference <see cref="IStagnationHeating"/>: convective by Sutton–Graves with the body's constant (<see cref="SuttonGraves"/>,
    /// <see cref="AtmosphereDefinition.StagnationHeatingConstant"/>); radiative by Tauber–Sutton for Earth air (<see cref="TauberSutton"/>)
    /// × <see cref="ThermalSettings.RadiativeFactor"/>, zero below <see cref="ThermalSettings.RadiativeMinSpeed"/> and held above
    /// <see cref="ThermalSettings.RadiativeMaxSpeed"/>. Earth is the only body with air today; a second atmosphere (Mars) brings its own
    /// radiative correlation with its data.
    /// </summary>
    public sealed class StagnationHeating : IStagnationHeating
    {
        readonly IBodyCatalog _bodies;
        readonly ThermalSettings _settings;

        public StagnationHeating(IBodyCatalog bodies, ThermalSettings settings)
        {
            _bodies = bodies;
            _settings = settings;
        }

        public bool Heats(BodyId body) => _bodies.Get(body).Atmosphere.StagnationHeatingConstant > 0;

        public StagnationFlux At(BodyId body, double density, double noseRadius, double speed)
        {
            double k = _bodies.Get(body).Atmosphere.StagnationHeatingConstant;
            if (!(k > 0))
            {
                return default;
            }

            double convective = SuttonGraves.StagnationFlux(k, density, noseRadius, speed);
            double radiative = speed >= _settings.RadiativeMinSpeed
                ? _settings.RadiativeFactor * TauberSutton.StagnationFlux(density, noseRadius, System.Math.Min(speed, _settings.RadiativeMaxSpeed))
                : 0;
            return new StagnationFlux(convective, radiative);
        }
    }
}
