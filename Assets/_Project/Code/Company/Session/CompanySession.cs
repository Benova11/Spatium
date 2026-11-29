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

        CommandResult Apply(ICompanyCommand command);

        /// <summary>Undo the last accepted command: the year is replayed from the seed without it. False when there is nothing to undo.</summary>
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
            Current = _newGame.Create(_seed, _identity);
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
            if (_history.Count == 0)
                return false;
            var keep = _history.GetRange(0, _history.Count - 1);
            Start(_seed, _identity);
            foreach (var c in keep)
                Apply(c);
            return true;
        }
    }
}
