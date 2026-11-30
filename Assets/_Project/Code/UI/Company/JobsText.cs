using System.Collections.Generic;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.State;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Jobs screen's words (year-one UX §3, §9; S8 T4), the one table: the page's head and hint, a job card's rows — what the job
    /// needs against what the rocket carries, the pay, the deadline, the rival's interest — the "what you have" strip and a Manifest
    /// row's load. Every number is the read models', formatted by <see cref="ICompanyFormatter"/>.
    /// </summary>
    public static class JobsText
    {
        public const string Title = "OPEN JOBS", Have = "WHAT YOU HAVE", Manifest = "MANIFEST";
        public const string TakeTheJob = "Take the job", Decline = "Decline", OpenDesignDesk = "Open design desk";
        public const string Up = "↑", Down = "↓", Hold = "Hold", Release = "Release";
        public const string NoJobs = "No open jobs. New ones come with the months.";
        public const string Prize = "PRIZE · the first to fly it wins";

        /// <summary>On a job the rocket cannot reach or carry (UX gate, must-fix 4): taking it is still the move.</summary>
        public const string StretchAdvice = "Take it, then stretch the rocket — open the design desk";

        /// <summary>A slot after the deadline, both dates in plain words: <c>flies 1 Sep · due 31 Jul</c>.</summary>
        public static string Late(ICompanyFormatter f, int flightDay, bool afterTheYear, int deadlineDay) =>
            "flies " + (afterTheYear ? "next year" : f.Date(flightDay)) + " · due " + f.Date(deadlineDay);

        /// <summary>A Manifest row's amber line: the job it would miss, and both dates.</summary>
        public static string LateRow(ICompanyFormatter f, ManifestRowView row, string jobName) =>
            jobName + " " + Late(f, row.EstimatedDay, row.FliesAfterTheYear, row.LateDeadlineDay);

        /// <summary>Said under the cards the moment a job is signed onto a slot that is already late.</summary>
        public static string SignedLate(ICompanyFormatter f, JobView job) =>
            job.Title + " is signed, but its only slot is late: " + Late(f, job.FlightDay, job.FliesAfterTheYear, job.DeadlineDay) +
            ". Move it up the Manifest or build faster, or it is missed.";

        /// <summary><c>Your rocket: Wren Block 1 · from Sable Point, 28.5° N</c>.</summary>
        public static string Rocket(ICompanyFormatter f, DesignView design, CompanyView company) =>
            "Your rocket: " + design.Name + " Block " + f.Count(design.Block) + " · from " + company.LaunchSite + ", " + f.Latitude(company.LaunchSiteLatitudeDeg);

        /// <summary>The page hint: the gloss of "speed to spare", with the rules' own safe margin.</summary>
        public static string Hint(ICompanyFormatter f, double safeMarginMs) =>
            "\"Speed to spare\" is what the rocket has left after delivering. Under " + f.Speed(safeMarginMs) + " is a real risk.";

        public static string Customer(JobView job) => job.Customer + " · " + job.What;

        public static string Payload(ICompanyFormatter f, JobView job) => "Payload " + f.Tonnes(job.PayloadKg) + " to " + job.DestinationName.ToLowerInvariant();

        /// <summary>What the job needs against what the rocket has: the most the block carries there, and whether that is flown or estimated.</summary>
        public static string Carries(ICompanyFormatter f, JobView job, DesignView design) =>
            design.Name + " Block " + f.Count(design.Block) + " carries " + f.Tonnes(job.CarriesKg) + " there · " + Basis(job.Fit.Basis);

        /// <summary>The one table from what a number rests on to its word.</summary>
        public static string Basis(PerformanceBasis basis)
        {
            switch (basis)
            {
                case PerformanceBasis.Proven: return "proven by flying";
                case PerformanceBasis.Awaited: return "estimate, being proven";
                case PerformanceBasis.Refused: return "the proof found no way";
                default: return "estimate";
            }
        }

        public static string Terms(ICompanyFormatter f, JobView job) =>
            "Pays " + f.Money(job.PayM) + (job.IsPrize ? string.Empty : " · Fly by " + f.DateWithYear(job.DeadlineDay));

        /// <summary>The rival's line on a card: its bid date on an open job, or that it has the job and when it flies; empty for none.</summary>
        public static string Rival(ICompanyFormatter f, JobView job, string rivalShortName, int today) =>
            job.Status == JobStatus.RivalSigned
                ? rivalShortName + " signed" + (job.RivalFlyDay >= 0 ? " · flies " + f.Date(job.RivalFlyDay) : string.Empty)
                : job.Status == JobStatus.Open ? BoardText.RivalBid(f, job, rivalShortName, today) : string.Empty;

        /// <summary>A card's tag beside its title: signed and where it stands, or a prize.</summary>
        public static string Tag(ICompanyFormatter f, JobView job, int flightPosition) =>
            job.Status == JobStatus.Signed
                ? BoardText.Signed + " · " + (flightPosition > 0 ? "on flight " + f.Count(flightPosition) : "not on a flight yet")
                : job.IsPrize ? Prize : string.Empty;

        // ---- What you have -------------------------------------------------------------------------------------------------------

        public static string HavePad(ICompanyFormatter f, FactoryAndPadView factory, int today) =>
            "Pad 1 · " + (factory.PadFreeFromDay <= today ? "free" : "free from " + f.Date(factory.PadFreeFromDay));

        public static string HaveFactory(ICompanyFormatter f, FactoryAndPadView factory, DesignView design, int today) =>
            "Factory · " + f.Count(factory.RocketsReady) + " ready · next " + design.Name + " " + f.Date(factory.NextReadyDay) + " (" +
            f.Days(System.Math.Max(0, factory.NextReadyDay - today)) + ")";

        public static string HaveCash(ICompanyFormatter f, CompanyView company, DesignView design) =>
            "Cash " + f.Money(company.CashM) + " · a lost rocket costs about " + f.Money(design.CostToBuild.TotalM);

        // ---- Manifest ------------------------------------------------------------------------------------------------------------

        /// <summary><c>1  Wren B1 · 2 Jul · Low orbit · Lattice swarm + 2 own satellites + market cargo 1.20 t · 3.40 t</c>.</summary>
        public static string ManifestRow(ICompanyFormatter f, ManifestRowView row, string destinationName, IReadOnlyList<string> jobNames)
        {
            var load = new System.Text.StringBuilder();
            for (int i = 0; i < jobNames.Count; i++)
            {
                load.Append(load.Length > 0 ? " + " : string.Empty).Append(jobNames[i]);
            }

            if (row.OwnSatellites > 0)
            {
                load.Append(load.Length > 0 ? " + " : string.Empty).Append(f.Count(row.OwnSatellites)).Append(row.OwnSatellites == 1 ? " own satellite" : " own satellites");
            }

            if (row.MarketCargoKg > 0)
            {
                load.Append(load.Length > 0 ? " + " : string.Empty).Append("market cargo ").Append(f.Tonnes(row.MarketCargoKg));
            }

            return f.Count(row.Position) + "  " + row.DesignName + " B" + f.Count(row.Block) + " · " + f.Date(row.EstimatedDay) + " · " + destinationName + " · " +
                   (load.Length > 0 ? load + " · " : string.Empty) + f.Tonnes(row.PayloadKg);
        }
    }
}
