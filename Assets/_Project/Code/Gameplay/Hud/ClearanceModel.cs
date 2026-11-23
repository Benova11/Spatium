using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The airless ascent's <c>CLR</c> row as the HUD shows it (UX return-and-entry §6.1, S5 T8).</summary>
    public interface IClearanceModel
    {
        bool Shown { get; }

        /// <summary>The least height over the terrain along the path ahead, m.</summary>
        double Least { get; }

        /// <summary>How far ahead along the surface it comes, m.</summary>
        double Range { get; }

        /// <summary>When it comes, s from now (UX §6.1: <c>CLR 424 m in 14s</c>).</summary>
        double Time { get; }

        ReadoutLevel Level { get; }
    }

    /// <summary>
    /// Builds <see cref="IClearanceModel"/> after <see cref="LandingHudModel"/>: Core's clearance ahead (<see cref="ITerrainClearance"/>) over the
    /// HUD's horizon, while <see cref="SurfaceColumnRules.ClearanceShown"/> holds, refreshed at the slow read-out rate (it samples the
    /// terrain), graded by <see cref="SurfaceColumnRules.ClearanceLevel"/>.
    /// </summary>
    public sealed class ClearanceModel : IFramePresenter, IClearanceModel
    {
        readonly IUniverseReader _universe;
        readonly IFlightHudModel _hud;
        readonly ILandingHudModel _landing;
        readonly ITerrainClearance _clearance;
        readonly HudSettings _settings;
        float _age = float.PositiveInfinity;

        public ClearanceModel(IUniverseReader universe, IFlightHudModel hud, ILandingHudModel landing, ITerrainClearance clearance, HudSettings settings)
        {
            _universe = universe;
            _hud = hud;
            _landing = landing;
            _clearance = clearance;
            _settings = settings;
        }

        public bool Shown { get; private set; }
        public double Least { get; private set; } = double.NaN;
        public double Range { get; private set; } = double.NaN;
        public double Time { get; private set; } = double.NaN;
        public ReadoutLevel Level { get; private set; }

        public void Present(float frameSeconds)
        {
            bool shown = _hud.HasVehicle && !_hud.VehicleLost
                         && SurfaceColumnRules.ClearanceShown(_landing.SurfaceColumn, _landing.Landed, _landing.DescentPhase != Spatium.Core.Flight.ProgramPhase.None, _hud.Thrust);
            if (!shown)
            {
                Shown = false;
                _age = float.PositiveInfinity;
                return;
            }

            _age += frameSeconds;
            if (Shown && _age < _settings.SlowReadoutSeconds)
            {
                return;
            }

            _age = 0f;
            Shown = _clearance.TryGetAhead(_universe.ActiveVehicleId, _settings.ClearanceHorizonSeconds, _settings.ClearanceStepSeconds, out ClearanceAhead ahead);
            Least = ahead.Least;
            Range = ahead.Range;
            Time = ahead.Time;
            Level = Shown ? SurfaceColumnRules.ClearanceLevel(ahead.Least, ahead.Time, _settings.ClearanceCaution, _settings.ClearanceWarning) : ReadoutLevel.None;
        }
    }
}
