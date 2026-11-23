using System;
using System.Collections.Generic;

namespace Spatium.Services.Storage
{
    /// <summary>
    /// The engine-side sections a flight save carries (S6 T5): each owner registers its <see cref="IFlightSaveSection"/> here once, at
    /// construction (the hint feed: hints shown once per save; later, flight-scoped settings). The saver captures every registered section,
    /// the loader restores each by key and resets the owners a save does not mention. Main thread.
    /// </summary>
    public interface IFlightSaveSections
    {
        /// <summary>The sections registered so far, in registration order.</summary>
        IReadOnlyList<IFlightSaveSection> All { get; }

        /// <summary>Adds an owner's section; its key must be unique.</summary>
        void Register(IFlightSaveSection section);
    }

    /// <inheritdoc cref="IFlightSaveSections"/>
    public sealed class FlightSaveSections : IFlightSaveSections
    {
        readonly List<IFlightSaveSection> _sections = new List<IFlightSaveSection>();

        public IReadOnlyList<IFlightSaveSection> All => _sections;

        public void Register(IFlightSaveSection section)
        {
            if (section == null) throw new ArgumentNullException(nameof(section));
            foreach (IFlightSaveSection known in _sections)
            {
                if (known.Key == section.Key) throw new ArgumentException($"a save section '{section.Key}' is already registered", nameof(section));
            }

            _sections.Add(section);
        }
    }
}
