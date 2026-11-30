using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.State;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Watch;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Watch screen's words (year-one UX §5, §9; the one table). The flight director speaks in the present tense, in call-outs, with
    /// numbers spoken ("one point four") and no names; a failure is said in physical terms, calmly. Every number has its unit.
    /// </summary>
    public static class WatchText
    {
        public const string NewCompany = "NEW COMPANY", NameHint = "Name", Clock = "MISSION TIME", Altitude = "ALTITUDE", Speed = "SPEED",
            Reserve = "UPPER-STAGE FUEL RESERVE", Director = "FLIGHT DIRECTOR", Footer = "The rocket flies itself. You watch.",
            WatchTheLaunch = "Watch the launch  Enter", GoToTheBoard = "Go to the Board  Enter", Skip = "Skip ▸  N", ToResult = "Skip to result  End", Camera = "Camera  V",
            OpenDesignDesk = "Open design desk", Board = "Board  Enter", NotCounting = "—", Lost = "✕ LOST", NotReached = "orbit not reached",
            Live = "● LIVE", Result = "RESULT", PadReady = "Weather: go · Range: go · Rocket: go",
            FlightKeys = "Company flights fly themselves. Hand-flying is in the Test Range.",
            ForecastAtOrbit = "forecast at orbit", AtOrbit = "at orbit", Low = "◆ LOW", Short = "✕ SHORT", Good = "✓";

        /// <summary>The chapters of a launch to orbit, in the beats' order (UX §5.2; the release is the mock-up's DEPLOY).</summary>
        public static readonly IReadOnlyList<string> Chapters = new[] { "LIFT-OFF", "MAX-Q", "STAGING", "NOSE COVER", "CUT-OFF", "DEPLOY" };

        static readonly string[] ShotNames = { "pad", "long lens", "chase", "onboard", "nose", "upper stage", "payload" };

        static readonly string[] Digits = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };

        static readonly string[] Small =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen",
            "seventeen", "eighteen", "nineteen", "twenty",
        };

        static readonly string[] Tens = { string.Empty, "ten", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety" };

        /// <summary>Where a part failed, by the company's beat (<c>FlightBeat</c>: lift-off, max-q, staging, the upper stage's burn, orbit).</summary>
        static readonly string[] BeatWords = { "at lift-off", "at max-q", "at staging", "on the upper stage", "just short of orbit" };

        public static string CameraLine(DirectorShotKind shot, bool manual) => "Camera: " + ShotNames[(int)shot] + (manual ? " (yours)" : string.Empty);

        public static string PadSite(string site, double latitudeDegrees) =>
            "Pad 1 · " + site + " · " + Math.Abs(latitudeDegrees).ToString("0.0", CultureInfo.InvariantCulture) + "° " + (latitudeDegrees < 0 ? "S" : "N");

        /// <summary>"Carrying Relay-1 to low orbit. Your own relay satellite, a lone demonstrator on a trial contract."</summary>
        public static string Carrying(WatchTicket ticket) =>
            "Carrying " + ticket.Cargo + " to " + ticket.DestinationName.ToLowerInvariant() + "." + (ticket.Note.Length > 0 ? " " + ticket.Note : string.Empty);

        /// <summary>The pad's line while the launch waits: the rehearsals as the count (UX §1.2), then the day's numbers, then the go.</summary>
        public static string PadStatus(WatchStage stage, ProofActivity proof, ICompanyFormatter format)
        {
            switch (stage)
            {
                case WatchStage.AwaitingProof:
                    return proof != null && proof.Running && proof.Planned > 0
                        ? "Checking the flight in the simulation (" + format.Count(proof.Flights) + " of " + format.Count(proof.Planned) + "). Lift-off follows when it is done."
                        : "Checking the flight in the simulation. Lift-off follows when it is done.";
                case WatchStage.Planning:
                    return "The check is done · loading today's numbers";
                default:
                    return PadReady;
            }
        }

        /// <summary>The pad's own count line: nothing counts before the launch is asked for, so it shows no frozen number (UX gate, must-fix 1).</summary>
        public static string LiftOffIn(WatchStage stage) => stage == WatchStage.Ready ? "Lift-off on your word" : "Lift-off in " + NotCounting;

        /// <summary>The reserve's figure on a flight that was lost: what it stood at, struck through, and that it is lost — never "to spare".</summary>
        public static string ReserveLost(ICompanyFormatter format, double reserve) => "<s>" + format.Percent(Math.Max(0, reserve)) + "</s>  " + Lost;

        /// <summary>
        /// What a lost flight leaves the company with, from the model (UX gate, must-fix 3): what is grounded and until when, or that
        /// nothing is; and what the customers on board decided.
        /// </summary>
        public static string WhatFollows(FlightAftermathView aftermath, ICompanyFormatter format)
        {
            if (aftermath == null)
            {
                return "The Board has the customers' answers and what stands down.";
            }

            string grounded = aftermath.GroundedThroughDay >= 0
                ? "Every rocket with " + aftermath.GroundedEngineName + " engines is grounded through " + format.Date(aftermath.GroundedThroughDay) + " (" +
                  string.Join(", ", aftermath.GroundedDesigns) + "). The Board asks whether to pay to shorten that."
                : aftermath.StandsDownThroughDay >= 0
                    ? aftermath.DesignName + " stands down through " + format.Date(aftermath.StandsDownThroughDay) + " while the failure is looked into. No engine is grounded."
                    : "Nothing is grounded: the next rocket can fly.";
            string again = aftermath.JobsFlyingAgain.Count > 0 ? " " + string.Join(", ", aftermath.JobsFlyingAgain) + " will fly again with you, at a lower price." : string.Empty;
            string gone = aftermath.JobsGone.Count > 0 ? " " + string.Join(", ", aftermath.JobsGone) + (aftermath.JobsGone.Count == 1 ? " has" : " have") + " gone elsewhere." : string.Empty;
            return grounded + again + gone;
        }

        public static string SpeedOf(ICompanyFormatter format, double target) => double.IsNaN(target) ? string.Empty : "of " + format.SpeedNumber(target);

        public static string ReserveSub(bool live, bool final, ICompanyFormatter format, double proven) =>
            (final ? AtOrbit : live ? ForecastAtOrbit : "Prove's forecast, adjusted") + " · Prove said " + format.Percent(proven);

        public static string SpareLine(ICompanyFormatter format, double spare) =>
            spare >= 0 ? format.FlightSpeed(spare) + " to spare" : "short by " + format.FlightSpeed(-spare);

        public static string ReserveValue(ICompanyFormatter format, double reserve, ReserveTone tone) =>
            format.Percent(Math.Max(0, reserve)) + "  " + (tone == ReserveTone.Short ? Short : tone == ReserveTone.Low ? Low : Good);

        /// <summary>
        /// The number a call's line is worded from, as the line shows it (beside <see cref="Call"/>, whose words it keys): the last
        /// seconds are counted in whole seconds, so that line is worded once a second and not once a frame.
        /// </summary>
        public static long CallKey(WatchCall call, double value) =>
            call == WatchCall.LastSeconds ? (long)Math.Ceiling(value) : (long)Math.Round(value * 1000.0);

        /// <summary>The flight director's line for a call (≤ 90 characters, sentence case).</summary>
        public static string Call(WatchCall call, double value, WatchTicket ticket, IWatchReadout readout, ProofActivity proof, ICompanyFormatter format, int boosterEngines)
        {
            switch (call)
            {
                case WatchCall.AwaitingProof:
                    return proof != null && proof.Running && proof.Planned > 0
                        ? "Checking the flight in the simulation, " + Number(proof.Flights) + " of " + Number(proof.Planned) + ". Lift-off follows when it is done."
                        : "Checking the flight in the simulation. Lift-off follows when it is done.";
                case WatchCall.Planning:
                    return "Loading today's numbers into the flight computer.";
                case WatchCall.Ready:
                    return "The rocket is ready. Waiting for your word.";
                case WatchCall.Count:
                    return "Even on the pad we are moving at " + format.SpeedNumber(value) + " metres a second with the Earth's spin. Orbit needs " +
                           format.SpeedNumber(readout.TargetSpeed) + ".";
                case WatchCall.LiftOff:
                    return "Lift-off.";
                case WatchCall.TowerClear:
                    return "Tower clear. Pitching over downrange; " + (boosterEngines > 1 ? "all " + Number(boosterEngines) + " engines look" : "the engine looks") + " good.";
                case WatchCall.MaxQ:
                    return "Max-q: the hardest push of the air. Through it.";
                case WatchCall.Staging:
                    return "Booster cut-off. Separation. Second engine is lit.";
                case WatchCall.NoseCover:
                    return "Nose cover is away.";
                case WatchCall.Reserve:
                    return value <= 0 ? "Reserve is gone. We are short."
                        : "Reserve " + Spoken(value * 100.0) + " per cent." + (readout.Tone == ReserveTone.Low ? " That is low." : string.Empty);
                case WatchCall.LastSeconds:
                    return value > 1 ? Capital(Number((int)Math.Ceiling(value))) + " seconds." : "Cut-off.";
                case WatchCall.Orbit:
                    return "Cut-off. We are in orbit.";
                case WatchCall.Released:
                    return ticket.Cargo + " is free and talking to the ground.";
                case WatchCall.PartFailed:
                    return "We have lost the engines " + BeatWords[Math.Min(BeatWords.Length - 1, Math.Max(0, (int)value))] + ". The vehicle will not reach orbit.";
                case WatchCall.FellShort:
                    return "Guidance: the upper stage cannot reach orbit. It ends " + format.FlightSpeed(value) + " short.";
                default:
                    return string.Empty;
            }
        }

        /// <summary>"FLIGHT 1 · COMPLETE" / "FLIGHT 4 · LOST   T+ 00:01:12".</summary>
        public static string ResultKicker(FlightRecord record, ICompanyFormatter format, double lostAt) =>
            "FLIGHT " + format.Count(record.Number) + (record.Succeeded ? " · COMPLETE" : " · LOST   " + format.MissionClock(lostAt));

        public static string ResultHeadline(WatchTicket ticket) =>
            ticket.Cargo.ToUpperInvariant() + " · " + ticket.DestinationName.ToLowerInvariant() + " · " + (ticket.Record.Succeeded ? "delivered" : "not delivered");

        /// <summary>Cause first, in physical terms (UX §5.4).</summary>
        public static string WhatHappened(FlightRecord record, ICompanyFormatter format) =>
            record.FailureKind == FlightFailureKind.Shortfall
                ? "The upper stage did not have the fuel to reach orbit: it ends " + format.FlightSpeed(-record.ActualSpeedToSpareMs) + " short. The payload comes back down with it."
                : Capital(record.FailurePart) + ": " + record.FailureCause + ". The rocket could not reach orbit.";

        public static string Money(WatchTicket ticket, ICompanyFormatter format) =>
            !ticket.Record.Succeeded ? string.Empty
            : ticket.MonthlyIncomeM > 0 ? format.SignedMoney(ticket.MonthlyIncomeM) + " a month"
            : ticket.Record.PaidM > 0 ? format.SignedMoney(ticket.Record.PaidM)
            : string.Empty;

        /// <summary>A whole number as the flight director says it: words to ninety-nine, figures above.</summary>
        static string Number(int value)
        {
            if (value >= 0 && value < Small.Length)
            {
                return Small[value];
            }

            if (value > 0 && value < 100)
            {
                return Tens[value / 10] + (value % 10 == 0 ? string.Empty : "-" + Small[value % 10]);
            }

            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"one point four" — a number to one decimal, digit by digit.</summary>
        static string Spoken(double value)
        {
            double rounded = Math.Round(Math.Abs(value), 1);
            int whole = (int)Math.Floor(rounded);
            int tenth = (int)Math.Round((rounded - whole) * 10);
            return Number(whole) + " point " + Digits[Math.Min(9, Math.Max(0, tenth))];
        }

        static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
