using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Mission
{
    /// <summary>
    /// What the mission record reads off the vehicle and the site (UX gate B9): the stack's remaining vacuum Δv, the crew seats aboard,
    /// the stages whose engines are burning (labelled as the HUD labels them, <c>S9 DESCENT</c>) and the Sun's elevation over a site.
    /// One facade so the recorder keeps a small constructor; each number has its home elsewhere (<see cref="IStageStack"/>,
    /// <see cref="IStageRoles"/>, the command module's data, <see cref="ILandingSiteReadouts"/>).
    /// </summary>
    public interface IMissionVehicleFacts
    {
        /// <summary>The whole remaining vacuum Δv of the vehicle, m/s.</summary>
        double TotalDeltaV(VehicleId vehicle);

        /// <summary>The crew seats of every command module aboard (the summary's <c>2 crew</c>; the crew is implied, ADR-0017).</summary>
        int CrewSeats(VehicleState vehicle);

        /// <summary>Adds the label of each stage with an engine making thrust now to <paramref name="into"/> (once each).</summary>
        void AddBurningStages(VehicleState vehicle, List<string> into);

        /// <summary>The Sun's elevation above the horizon at a site, rad.</summary>
        double SunElevation(BodyId body, double latitude, double longitude, double time);
    }

    /// <inheritdoc cref="IMissionVehicleFacts"/>
    public sealed class MissionVehicleFacts : IMissionVehicleFacts
    {
        readonly IStageStack _stack;
        readonly IStageRoles _roles;
        readonly IPartCatalog _parts;
        readonly ILandingSiteReadouts _sites;
        readonly StageSummary[] _summaries = new StageSummary[16];

        public MissionVehicleFacts(IStageStack stack, IStageRoles roles, IPartCatalog parts, ILandingSiteReadouts sites)
        {
            _stack = stack;
            _roles = roles;
            _parts = parts;
            _sites = sites;
        }

        public double TotalDeltaV(VehicleId vehicle) => _stack.TotalDeltaV(vehicle);

        public int CrewSeats(VehicleState vehicle)
        {
            int seats = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartDefinition definition = _parts.Get(vehicle.Parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command)
                    {
                        seats += command.CrewSeats;
                    }
                }
            }

            return seats;
        }

        public void AddBurningStages(VehicleState vehicle, List<string> into)
        {
            int count = _stack.Compute(vehicle.Id, _summaries);
            for (int i = 0; i < count; i++)
            {
                StageSummary stage = _summaries[i];
                if (!stage.Burning || stage.Activation < 0)
                {
                    continue;
                }

                // The HUD's stage label (FlightHudModel.StageLabel's form): the activation number, then the stage's role.
                string role = _roles.RoleOf(vehicle, stage.Activation);
                string label = role.Length > 0 ? "S" + (stage.Activation + 1) + " " + role : "S" + (stage.Activation + 1);
                if (!into.Contains(label))
                {
                    into.Add(label);
                }
            }
        }

        public double SunElevation(BodyId body, double latitude, double longitude, double time) => _sites.SunElevation(body, latitude, longitude, time);
    }
}
