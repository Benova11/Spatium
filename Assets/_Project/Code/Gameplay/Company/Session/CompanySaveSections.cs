using System;
using Spatium.Company.Definitions;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.OrbitalAssets;
using Spatium.Services.Storage;

namespace Spatium.Gameplay.Company.Session
{
    /// <summary>
    /// The company year in a save (S8 T3; key <c>company</c>): the whole state, proofs included, and how far its event stream had been
    /// shown — a <see cref="CompanySnapshot"/> the save codec walks. The scope lists it first among its sections.
    /// </summary>
    public sealed class CompanySaveSection : IFlightSaveSection
    {
        public const string SectionKey = "company";

        readonly ICompanySession _session;
        readonly ICompanyStateSource _source;
        readonly ICompanyStateCopier _copier;
        readonly IYearRun _run;
        readonly ScenarioDefinition _scenario;

        public CompanySaveSection(ICompanySession session, ICompanyStateSource source, ICompanyStateCopier copier, IYearRun run, ScenarioDefinition scenario)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
        }

        public string Key => SectionKey;

        public object Capture() => new CompanySnapshot { State = _copier.Copy(_source.Current), EventsShown = _run.EventsShown };

        public void Restore(object value)
        {
            if (!(value is CompanySnapshot snapshot) || snapshot.State == null)
            {
                throw new ArgumentException("The save's company section holds no company.", nameof(value));
            }

            if (snapshot.State.ScenarioId != _scenario.Id)
            {
                throw new ArgumentException($"The save is of the scenario '{snapshot.State.ScenarioId}'; this build plays '{_scenario.Id}'.", nameof(value));
            }

            _session.Restore(snapshot.State);
            _run.Begin(snapshot.EventsShown);
        }

        /// <summary>A save without a company is not a company save: refused (this section is the first restored, so nothing has changed yet).</summary>
        public void ResetToDefault() => throw new ArgumentException("The save holds no company.");
    }

    /// <summary>
    /// The orbital asset registry in a save (S8 T3; key <c>orbital-assets</c>): its records and id sequence, as a private copy. A save
    /// without it (made before assets were kept) loads with an empty registry.
    /// </summary>
    public sealed class OrbitalAssetsSaveSection : IFlightSaveSection
    {
        public const string SectionKey = "orbital-assets";

        readonly IOrbitalAssetRegistry _registry;
        readonly OrbitalAssetRegistryState _state;

        public OrbitalAssetsSaveSection(IOrbitalAssetRegistry registry, OrbitalAssetRegistryState state)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        public string Key => SectionKey;

        public object Capture()
        {
            // Records are immutable: a new list of the same records is a private copy.
            var copy = new OrbitalAssetRegistryState { NextId = _state.NextId };
            copy.Records.AddRange(_state.Records);
            return copy;
        }

        public void Restore(object value)
        {
            if (!(value is OrbitalAssetRegistryState saved))
            {
                throw new ArgumentException("The save's orbital-assets section holds no registry.", nameof(value));
            }

            _registry.Restore(saved);
        }

        public void ResetToDefault() => _registry.Restore(new OrbitalAssetRegistryState());
    }
}
