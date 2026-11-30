using System;
using Spatium.App.Installers;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.UI.Company;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The company scene's composition root (S8 T3; ADR-0025): everything that lives as long as a company year is on screen — the pure
    /// company game (<see cref="CompanyRulesInstaller"/>), the real flight side behind its contracts
    /// (<see cref="CompanyFlightInstaller"/>), and the session, proofs, saves, screens and Board
    /// (<see cref="CompanySessionInstaller"/>). Parented to <see cref="RootLifetimeScope"/>; the scene and these references are written
    /// by <c>CompanySceneBuilder</c>. Leaving the scene disposes the scope: the proof under way is cancelled with it.
    /// </summary>
    public sealed class CompanyLifetimeScope : LifetimeScope
    {
        [Header("Data (the game's own assets: the flight side flies what the sandbox flies)")]
        [SerializeField] UniverseAsset _universe;
        [SerializeField] PartLibraryAsset _partLibrary;
        [SerializeField] SimulationSettingsAsset _simulation;
        [SerializeField] PlanningSettingsAsset _planningSettings;
        [SerializeField] FlightControlSettings _flightControl;

        [Header("Scene")]
        [SerializeField] BoardView _board;
        [SerializeField] JobsView _jobs;
        [SerializeField] RecordView _record;
        [SerializeField] DesignDeskView _desk;
        [Tooltip("The scene's own camera and volume: off while the launch scene is up for a watched flight.")]
        [SerializeField] Spatium.Gameplay.Company.Watch.CompanyBackdropView _backdrop;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_universe == null || _partLibrary == null || _simulation == null || _planningSettings == null || _flightControl == null || _board == null ||
                _jobs == null || _record == null || _desk == null || _backdrop == null)
            {
                throw new InvalidOperationException($"{nameof(CompanyLifetimeScope)} is missing references. Run Spatium/Setup/Set up project.");
            }

            CompanyRulesInstaller.Register(builder);
            CompanyFlightInstaller.Register(builder, new CompanyFlightAssets(_universe, _partLibrary, _simulation, _planningSettings, _flightControl));
            CompanySessionInstaller.Register(builder, new CompanyScreenViews(_board, _jobs, _record), _backdrop);
            // The Watch scene's scope is a child of this one (WatchSceneStage parents it).
            builder.RegisterInstance(new WatchSceneParent(this));
            CompanyDeskInstaller.Register(builder, _desk);

            builder.RegisterEntryPoint<CompanySessionController>();
        }
    }
}
