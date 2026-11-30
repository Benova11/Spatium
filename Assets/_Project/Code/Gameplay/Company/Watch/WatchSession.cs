using System;
using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Company.Watch
{
    /// <summary>
    /// When a watched flight flies (S8 T6): the launch scene opens on the company's day — the universe's start moved on by whole mean
    /// solar days, so the pad stands at the same hour of the morning whatever the date — and lift-off is the count later, on the
    /// simulation's clock. One home: the scene's clock starts from it and the orbital records are dated by it, watched or skipped.
    /// </summary>
    public interface IWatchCalendar
    {
        /// <summary>The simulation time the launch scene opens at for a flight on <paramref name="dayOfYear"/>, s.</summary>
        double SceneTime(int dayOfYear);

        /// <summary>The simulation time of lift-off (the scene's opening plus the count: the count runs to T−0), s.</summary>
        double LiftOffTime(int dayOfYear);
    }

    public sealed class WatchCalendar : IWatchCalendar
    {
        /// <summary>A mean solar day, s: the Sun stands where it stood, to within the equation of time.</summary>
        const double SolarDay = 86400.0;

        readonly double _universeStart;
        readonly WatchSettings _settings;

        public WatchCalendar(double universeStart, WatchSettings settings)
        {
            _universeStart = universeStart;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public double SceneTime(int dayOfYear) => _universeStart + Math.Max(0, dayOfYear) * SolarDay;

        public double LiftOffTime(int dayOfYear) => SceneTime(dayOfYear) + _settings.Countdown;
    }

    /// <summary>
    /// The launch scene's session request for a watched flight: the block's vehicle from its sheet on the pad, nothing to revert to.
    /// Read by the flight scene's own startup (<c>SpawnLaunchVehicleCommand</c>, the pad's selection) in place of the game flow's.
    /// </summary>
    public sealed class WatchSessionRequest : ISessionRequestSource
    {
        readonly IWatchDeskReader _desk;
        SessionRequest _request;

        public WatchSessionRequest(IWatchDeskReader desk)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
        }

        public SessionRequest CurrentSession => _request ??= Build();

        SessionRequest Build()
        {
            WatchVehicle vehicle = _desk.Vehicle ?? throw new InvalidOperationException("The Watch scene opened with no flight on the desk.");
            VehicleBlueprint blueprint = vehicle.AsDrawn.Blueprint;
            return new SessionRequest(blueprint, VehicleAscentProgram.Defaults, AssemblyRequest.OpenCopyOf(blueprint, blueprint.Name), string.Empty);
        }
    }

    /// <summary>
    /// The parts a watched flight flies with: the vehicle's own catalogue — the stock parts and the design's sized ones — and, once the
    /// day's flight is planned, the same parts with the engines' day applied (only specific impulses differ: nothing on the pad changes).
    /// The desk lets the flight go the moment it is concluded, a few frames before the scene is gone: the catalogue it last had stays
    /// (gate-4 B-4: the scene's vehicle still reads its parts while it unloads).
    /// </summary>
    public sealed class WatchPartCatalog : IPartCatalog
    {
        readonly IWatchDeskReader _desk;
        IPartCatalog _last;

        public WatchPartCatalog(IWatchDeskReader desk)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
        }

        IPartCatalog Current
        {
            get
            {
                WatchPlan plan = _desk.Plan;
                WatchVehicle vehicle = _desk.Vehicle;
                if (plan != null)
                {
                    _last = plan.Vehicle.Parts;
                }
                else if (vehicle != null)
                {
                    _last = vehicle.AsDrawn.Parts;
                }

                return _last ?? throw new InvalidOperationException("The Watch scene has no flight on the desk.");
            }
        }

        public IReadOnlyList<PartDefinition> Parts => Current.Parts;

        public PartDefinition Get(string partId) => Current.Get(partId);

        public bool TryGet(string partId, out PartDefinition definition) => Current.TryGet(partId, out definition);
    }

    /// <summary>The watched flight's ascent program: the one its flight of record flew (the proof's trimmed program).</summary>
    public sealed class WatchAscentProgram : IAscentProgramSource
    {
        readonly IWatchDeskReader _desk;

        public WatchAscentProgram(IWatchDeskReader desk)
        {
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
        }

        AscentParameters _last;

        /// <summary>The plan's program; the one last read once the desk has let the flight go (the scene is unloading).</summary>
        public AscentParameters Program
        {
            get
            {
                WatchPlan plan = _desk.Plan;
                if (plan != null)
                {
                    _last = plan.Program;
                }

                return _last ?? throw new InvalidOperationException("The watched flight's plan is not in yet.");
            }
        }
    }

    /// <summary>
    /// Part art for a sheet's vehicle (S8 T6): a part the design sized for itself (<c>template@key-instance</c>), the payload's carrier
    /// and a scenario's engine variant wear their template's art, stretched along the axis by the part's length over the template's.
    /// A catalogue part is passed through.
    /// </summary>
    public sealed class WatchPartVisuals : IPartVisualLibrary
    {
        readonly IPartVisualLibrary _inner;
        readonly IWatchDeskReader _desk;
        readonly IPartCatalog _parts;

        public WatchPartVisuals(PartVisualLibrary inner, IWatchDeskReader desk, IPartCatalog parts)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
        }

        public bool TryGet(string partId, out GameObject prefab) => _inner.TryGet(Template(partId), out prefab);

        public float CentreAbovePivot(string partId) => _inner.CentreAbovePivot(Template(partId));

        public float AxialScale(string partId)
        {
            string template = Template(partId);
            if (string.Equals(template, partId, StringComparison.Ordinal) || !_parts.TryGet(partId, out PartDefinition own) ||
                !_parts.TryGet(template, out PartDefinition stock) || !(stock.Length > 0))
            {
                return 1f;
            }

            return (float)(own.Length / stock.Length);
        }

        string Template(string partId)
        {
            WatchVehicle vehicle = _desk.Vehicle;
            return vehicle != null && vehicle.Templates.TryGetValue(partId, out string template) ? template : partId;
        }
    }
}
