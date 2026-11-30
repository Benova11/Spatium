using System;

namespace Spatium.Gameplay.Company.Board
{
    /// <summary>
    /// The Board's tunables (immutable; one home, rules §9): how a run of time is shown, how much the strip, the wire and the lists
    /// hold, and how the map is drawn. The screens and the time run read them; nothing copies one.
    /// </summary>
    public sealed class BoardSettings
    {
        public BoardSettings(double runDaysPerSecond, double runMostSeconds, double runShareOfTheRest, int calendarDays, int calendarTickDays, int mostNotices, int newsShown, double newsSeconds,
            int boardManifestRows, int boardJobLines, int orbitPathPoints, double mapViewElevation, double mapSunOffset, double mapNearestEdge, double mapFurthestEdge)
        {
            if (runDaysPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(runDaysPerSecond));
            if (runMostSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(runMostSeconds));
            if (!(runShareOfTheRest > 0 && runShareOfTheRest < 1)) throw new ArgumentOutOfRangeException(nameof(runShareOfTheRest));
            if (calendarDays < 1 || calendarTickDays < 1) throw new ArgumentOutOfRangeException(nameof(calendarDays));
            if (orbitPathPoints < 8) throw new ArgumentOutOfRangeException(nameof(orbitPathPoints));
            RunDaysPerSecond = runDaysPerSecond;
            RunMostSeconds = runMostSeconds;
            RunShareOfTheRest = runShareOfTheRest;
            CalendarDays = calendarDays;
            CalendarTickDays = calendarTickDays;
            MostNotices = mostNotices;
            NewsShown = newsShown;
            NewsSeconds = newsSeconds;
            BoardManifestRows = boardManifestRows;
            BoardJobLines = boardJobLines;
            OrbitPathPoints = orbitPathPoints;
            MapViewElevation = mapViewElevation;
            MapSunOffset = mapSunOffset;
            MapNearestEdge = mapNearestEdge;
            MapFurthestEdge = mapFurthestEdge;
        }

        /// <summary>
        /// The prototype's values (UX §2): a run at about seven days a second and never longer than six (a month of it takes at most
        /// three quarters of what is left of the six: a single month runs at the full seven days a second); a 60-day strip with ten-day
        /// ticks; two notifications; the wire's last thirty items, turned every eight seconds; three Manifest rows and three job lines on
        /// the Board; an orbit drawn with 96 points, seen from 55° above the equator (an orbit tilted less than that to the equator is never seen
        /// edge-on) with the Sun 50° off the line of sight, the frame's edge between 1.6 and 12 Earth radii out.
        /// </summary>
        public static BoardSettings Default => new BoardSettings(7.0, 6.0, 0.75, 60, 10, 2, 30, 8.0, 3, 3, 96, 55.0 * Math.PI / 180.0, 50.0 * Math.PI / 180.0, 1.6, 12.0);

        /// <summary>How fast a run of time is shown, company days a second of the player's (UX §2.6).</summary>
        public double RunDaysPerSecond { get; }

        /// <summary>The longest a run is shown for, s: a longer gap runs faster.</summary>
        public double RunMostSeconds { get; }

        /// <summary>
        /// The share of what is left of <see cref="RunMostSeconds"/> that one month of a run may take (the run does not know how many
        /// months it will be): each later month gets less, so the whole never outlasts the limit.
        /// </summary>
        public double RunShareOfTheRest { get; }

        /// <summary>The calendar strip's span and its ticks, days.</summary>
        public int CalendarDays { get; }

        public int CalendarTickDays { get; }

        /// <summary>Notifications on the Board at once (UX §2.4).</summary>
        public int MostNotices { get; }

        /// <summary>The wire's panel holds this many of the newest items, and its line turns to the next every <see cref="NewsSeconds"/> (UX §2.5).</summary>
        public int NewsShown { get; }

        public double NewsSeconds { get; }

        /// <summary>The Board's own short lists: the Manifest's next flights and the open jobs' lines (the Jobs screen holds them all).</summary>
        public int BoardManifestRows { get; }

        public int BoardJobLines { get; }

        /// <summary>Points an orbit is drawn with.</summary>
        public int OrbitPathPoints { get; }

        /// <summary>The map's view: its height above the equator, and how far round from the Sun it stands, rad.</summary>
        public double MapViewElevation { get; }

        public double MapSunOffset { get; }

        /// <summary>The map's frame: its nearest edge is never closer to the Earth's centre than the first, never further than the second, Earth radii.</summary>
        public double MapNearestEdge { get; }

        public double MapFurthestEdge { get; }
    }
}
