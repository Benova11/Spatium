using System;
using System.Collections.Generic;
using Spatium.Company.Commands;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Gameplay.Company.Session
{
    /// <summary>
    /// Moves whenever the company's state does — a command accepted (the player's, or a proof coming in), a year started, restored or
    /// undone. Screens refresh their read models when it moves, never every frame (the readers are not cheap; gate-4 note).
    /// </summary>
    public interface ICompanyRevision
    {
        int Revision { get; }
    }

    /// <summary>
    /// The session every writer in the app goes through (a decorator over <see cref="CompanySession"/>, composed in the scope): the same
    /// year, with <see cref="ICompanyRevision"/> counted on each change.
    /// </summary>
    public sealed class TrackedCompanySession : ICompanySession, ICompanyRevision
    {
        readonly CompanySession _inner;

        public TrackedCompanySession(CompanySession inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public int Revision { get; private set; }

        public IReadOnlyList<ICompanyCommand> History => _inner.History;

        public void Start(string seed, CompanyIdentity identity)
        {
            _inner.Start(seed, identity);
            Revision++;
        }

        public void Restore(CompanyState saved)
        {
            _inner.Restore(saved);
            Revision++;
        }

        public CommandResult Apply(ICompanyCommand command)
        {
            CommandResult result = _inner.Apply(command);
            if (result.Accepted)
            {
                Revision++;
            }

            return result;
        }

        public bool Undo()
        {
            bool undone = _inner.Undo();
            if (undone)
            {
                Revision++;
            }

            return undone;
        }
    }
}
