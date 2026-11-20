using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The one home of the questions asked about a vehicle's modules (rules §7: category checks behind one query
    /// service) — whether engines are lit, firing, able to relight, whether clamps hold it. Guidance, the rails handoff,
    /// telemetry, staging and presentation ask here instead of each walking the modules with its own rule. Takes the part
    /// list so both the simulation's <see cref="VehicleState"/> and an <see cref="IVehicleReader"/> can ask.
    /// Allocation-free.
    /// </summary>
    public interface IVehicleModuleQuery
    {
        /// <summary>Is <paramref name="engine"/> lit (running, possibly at zero throttle)?</summary>
        bool IsIgnited(IEngineModuleReader engine);

        /// <summary>Is any engine lit?</summary>
        bool AnyEngineIgnited(IReadOnlyList<IPartReader> parts);

        /// <summary>Did any engine produce thrust in the last step?</summary>
        bool AnyEngineProducingThrust(IReadOnlyList<IPartReader> parts);

        /// <summary>
        /// Will an engine fire under <paramref name="commandedThrottle"/>: one still spooled up or producing thrust, or, with
        /// a command above 0, one lit or able to relight (<see cref="AnyEngineRestartable"/>).
        /// </summary>
        bool AnyEngineFiring(IReadOnlyList<IPartReader> parts, double commandedThrottle);

        /// <summary>Is any engine shut down (lit before, not flamed out) with a restart left, so a throttle-up relights it?</summary>
        bool AnyEngineRestartable(IReadOnlyList<IPartReader> parts);

        /// <summary>Does an unreleased launch clamp hold the vehicle?</summary>
        bool IsClamped(IReadOnlyList<IPartReader> parts);

        /// <summary>Does this part hold its vehicle with an unreleased launch clamp (where a held vehicle's support acts)?</summary>
        bool IsClamping(IPartReader part);

        /// <summary>The highest minimum throttle among the lit engines (the lowest throttle all of them can run at); 0 if none.</summary>
        double MinimumThrottle(IReadOnlyList<IPartReader> parts);

        /// <summary>The part's engine output for presentation: its spooled throttle while it produces thrust, else 0.</summary>
        double EngineLevel(IPartReader part);

        /// <summary>Does this part definition carry an engine (whatever its state)?</summary>
        bool HasEngine(PartDefinition part);
    }
}
