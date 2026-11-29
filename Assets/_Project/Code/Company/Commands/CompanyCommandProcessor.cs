using System;
using System.Collections.Generic;
using Spatium.Company.Rules;
using Spatium.Company.State;

namespace Spatium.Company.Commands
{
    /// <summary>The outcome of a command: the new state, or the unchanged one with the reasons it was refused.</summary>
    public sealed class CommandResult
    {
        CommandResult(CompanyState state, IReadOnlyList<string> reasons)
        {
            State = state;
            Reasons = reasons;
        }

        public bool Accepted => Reasons.Count == 0;
        public CompanyState State { get; }
        public IReadOnlyList<string> Reasons { get; }

        public static CommandResult Done(CompanyState state) => new CommandResult(state, Array.Empty<string>());
        public static CommandResult Refused(CompanyState unchanged, IReadOnlyList<string> reasons) => new CommandResult(unchanged, reasons);
    }

    /// <summary>The one entry point for player actions: applies a command to a copy of the state.</summary>
    public interface ICompanyCommandProcessor
    {
        CommandResult Apply(CompanyState state, ICompanyCommand command);
    }

    public sealed class CompanyCommandProcessor : ICompanyCommandProcessor
    {
        readonly ICompanyRules _rules;
        readonly ICompanyStateCopier _copier;
        readonly ICompanyCalendar _calendar;

        public CompanyCommandProcessor(ICompanyRules rules, ICompanyStateCopier copier, ICompanyCalendar calendar)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _copier = copier ?? throw new ArgumentNullException(nameof(copier));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public CommandResult Apply(CompanyState state, ICompanyCommand command)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (command == null)
                throw new ArgumentNullException(nameof(command));
            if (state.IsOver())
                return CommandResult.Refused(state, new[] { "The year is over." });
            var next = _copier.Copy(state);
            var month = next.Month;
            var day = _calendar.Today(next);
            var result = command.Execute(next, _rules);
            if (!result.Accepted)
                return CommandResult.Refused(state, result.Reasons);
            // Upkeep after every decision: a signed job on no flight goes on the first that can carry it (a new block or variant may now).
            if (!next.IsOver())
                _rules.Operations.Manifest.PlaceSignedJobs(next);
            if (command.Source == CommandSource.Player)
                next.Decisions.Add(new DecisionRecord { Index = next.Decisions.Count + 1, Month = month, DayOfYear = day, Kind = command.Kind, Text = command.Describe() });
            return CommandResult.Done(next);
        }
    }
}
