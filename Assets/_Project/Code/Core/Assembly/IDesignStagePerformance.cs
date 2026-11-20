namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Per-stage figures of a design without creating a vehicle in the universe: the design's blueprint is built into a
    /// detached <c>VehicleState</c> by the factory's own rules and handed to the flight's <c>IStageStack</c> (its design-time
    /// entry point), so the numbers are the ones that fly. Cheap enough for every ghost move (no aerodynamics, no loads).
    /// </summary>
    public interface IDesignStagePerformance
    {
        /// <summary>The stage figures of <paramref name="design"/>, each stage under its own condition.</summary>
        StagePerformance Evaluate(VehicleDesign design);

        /// <summary>The stage figures of an already built design vehicle (the full analysis builds it once and shares it).</summary>
        StagePerformance Evaluate(DesignVehicle vehicle);
    }
}
