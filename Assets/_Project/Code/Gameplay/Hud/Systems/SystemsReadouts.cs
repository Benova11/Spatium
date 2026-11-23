using Spatium.Core.Bodies;
using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Core's living-vehicle read-outs as one dependency of the systems read model (UX living-vehicle §15): power, life support, comms, attitude
    /// propellant, appendages, the next warp stop, sunlight, and what names things (stage stack and roles, bodies).
    /// </summary>
    public sealed class SystemsReadouts
    {
        public SystemsReadouts(IPowerReadouts power, ILifeSupportReadouts life, ICommsReadouts comms, IAttitudePropellantReadouts rcs,
            IAppendageReadouts appendages, ISystemStopReadouts stops, ISunlight sunlight, IStageStack stages, IStageRoles roles, IBodyCatalog bodies,
            IPartStageReadouts partStages, Spatium.Core.Mission.IMissionRecordReader mission)
        {
            Mission = mission;
            PartStages = partStages;
            Power = power;
            Life = life;
            Comms = comms;
            Rcs = rcs;
            Appendages = appendages;
            Stops = stops;
            Sunlight = sunlight;
            Stages = stages;
            Roles = roles;
            Bodies = bodies;
        }

        public IPowerReadouts Power { get; }
        public ILifeSupportReadouts Life { get; }
        public ICommsReadouts Comms { get; }
        public IAttitudePropellantReadouts Rcs { get; }
        public IAppendageReadouts Appendages { get; }
        public ISystemStopReadouts Stops { get; }
        public ISunlight Sunlight { get; }
        public IStageStack Stages { get; }
        public IStageRoles Roles { get; }
        public IBodyCatalog Bodies { get; }

        /// <summary>Which activation drops a part (an RCS host's tank is in no activation list).</summary>
        public IPartStageReadouts PartStages { get; }

        /// <summary>The mission record (whether TLI has been flown: the wings are stowed by plan until its cut-off, UX §2.5).</summary>
        public Spatium.Core.Mission.IMissionRecordReader Mission { get; }

        /// <summary>A body's name; empty for none or unknown.</summary>
        public string BodyName(BodyId body) => body.IsNone || !Bodies.Contains(body) ? string.Empty : Bodies.Get(body).Name;
    }
}
