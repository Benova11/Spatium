using System;
using Spatium.Company.Rules;

namespace Spatium.Company.Commands
{
    /// <summary>The design side of the rules a command can call.</summary>
    public interface IEngineering
    {
        IDesignOffice Designs { get; }
        IEngineLines Engines { get; }
        IProofDesk Proofs { get; }
    }

    /// <summary>The operations side: the Manifest and launches, the factory, the constellation.</summary>
    public interface IOperations
    {
        IManifest Manifest { get; }
        IManifestDispatcher Launches { get; }
        IFactory Factory { get; }
        IConstellationRules Constellation { get; }
    }

    /// <summary>Everything a command can do to the state, grouped by role (the facade commands are executed against).</summary>
    public interface ICompanyRules
    {
        IJobDesk Jobs { get; }
        IEngineering Engineering { get; }
        IOperations Operations { get; }
        IMonthEnd Calendar { get; }
        IQuestionDesk Questions { get; }
    }

    public sealed class Engineering : IEngineering
    {
        public Engineering(IDesignOffice designs, IEngineLines engines, IProofDesk proofs)
        {
            Designs = designs ?? throw new ArgumentNullException(nameof(designs));
            Engines = engines ?? throw new ArgumentNullException(nameof(engines));
            Proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
        }

        public IDesignOffice Designs { get; }
        public IEngineLines Engines { get; }
        public IProofDesk Proofs { get; }
    }

    public sealed class Operations : IOperations
    {
        public Operations(IManifest manifest, IManifestDispatcher launches, IFactory factory, IConstellationRules constellation)
        {
            Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            Launches = launches ?? throw new ArgumentNullException(nameof(launches));
            Factory = factory ?? throw new ArgumentNullException(nameof(factory));
            Constellation = constellation ?? throw new ArgumentNullException(nameof(constellation));
        }

        public IManifest Manifest { get; }
        public IManifestDispatcher Launches { get; }
        public IFactory Factory { get; }
        public IConstellationRules Constellation { get; }
    }

    public sealed class CompanyRules : ICompanyRules
    {
        public CompanyRules(IJobDesk jobs, IEngineering engineering, IOperations operations, IMonthEnd calendar, IQuestionDesk questions)
        {
            Jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
            Engineering = engineering ?? throw new ArgumentNullException(nameof(engineering));
            Operations = operations ?? throw new ArgumentNullException(nameof(operations));
            Calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            Questions = questions ?? throw new ArgumentNullException(nameof(questions));
        }

        public IJobDesk Jobs { get; }
        public IEngineering Engineering { get; }
        public IOperations Operations { get; }
        public IMonthEnd Calendar { get; }
        public IQuestionDesk Questions { get; }
    }
}
