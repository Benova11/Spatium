using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Company.Session
{
    /// <summary>
    /// The current company state, for the read models in this assembly. Screens never take this: they take the readers
    /// (<c>Spatium.Company.Reading</c>), which expose views without mutators.
    /// </summary>
    public interface ICompanyStateSource
    {
        CompanyState Current { get; }
    }

    /// <summary>A company year being played: start it, apply commands, undo by replay.</summary>
    public interface ICompanySession
    {
        void Start(string seed, CompanyIdentity identity);

        /// <summary>
        /// Takes up a saved year where it stood: <paramref name="saved"/> becomes the current state (the session keeps it; pass a copy).
        /// The commands that led to it are not in a save: undo goes back no further than this state.
        /// </summary>
        void Restore(CompanyState saved);

        CommandResult Apply(ICompanyCommand command);

        /// <summary>
        /// Undo the player's last decision: the year is replayed from its start (the seed, or the state it was restored from) without it,
        /// the flight side's reports after it applied again where they still have a record to go to. False when there is no decision to
        /// undo. The caller then has the proofs awaited made (<c>IProofService.ProvePending</c>).
        /// </summary>
        bool Undo();

        /// <summary>The accepted commands, in order (with the seed, a complete record of the game).</summary>
        IReadOnlyList<ICompanyCommand> History { get; }
    }

    public sealed class CompanySession : ICompanySession, ICompanyStateSource
    {
        readonly INewGame _newGame;
        readonly ICompanyCommandProcessor _processor;
        readonly List<ICompanyCommand> _history = new List<ICompanyCommand>();
        string _seed = string.Empty;
        CompanyIdentity _identity = new CompanyIdentity();
        // The state a restored year was taken up from (never changed: commands apply to copies); null for a year started from its seed.
        CompanyState _origin;

        public CompanySession(INewGame newGame, ICompanyCommandProcessor processor)
        {
            _newGame = newGame ?? throw new ArgumentNullException(nameof(newGame));
            _processor = processor ?? throw new ArgumentNullException(nameof(processor));
        }

        public CompanyState Current { get; private set; }

        public IReadOnlyList<ICompanyCommand> History => _history;

        public void Start(string seed, CompanyIdentity identity)
        {
            _seed = seed ?? string.Empty;
            _identity = identity ?? new CompanyIdentity();
            _history.Clear();
            _origin = null;
            Current = _newGame.Create(_seed, _identity);
        }

        public void Restore(CompanyState saved)
        {
            Current = saved ?? throw new ArgumentNullException(nameof(saved));
            _seed = saved.Seed ?? string.Empty;
            _identity = saved.Identity ?? new CompanyIdentity();
            _history.Clear();
            _origin = saved;
        }

        public CommandResult Apply(ICompanyCommand command)
        {
            if (Current == null)
                throw new InvalidOperationException("Start the session first.");
            var result = _processor.Apply(Current, command);
            if (result.Accepted)
            {
                Current = result.State;
                _history.Add(command);
            }
            return result;
        }

        public bool Undo()
        {
            // The last decision of the player's — not a proof the flight side reported after it (gate-4 S2).
            var last = -1;
            for (var i = _history.Count - 1; i >= 0 && last < 0; i--)
                if (_history[i].Source == CommandSource.Player)
                    last = i;
            if (last < 0)
                return false;
            var replay = new List<ICompanyCommand>(_history);
            replay.RemoveAt(last);
            _history.Clear();
            Current = _origin ?? _newGame.Create(_seed, _identity);
            // Everything else is applied again in order. A flight-side report that no longer has a record to go to (the proof of the sheet
            // the undone decision committed) is refused and drops out of the log; the proof service asks again for what is then awaited.
            foreach (var c in replay)
                Apply(c);
            return true;
        }
    }
}
