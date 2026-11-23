using Spatium.Core.Flight;
using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>A vehicle's standing commands and control memory (saved): what the Control phase last decided.</summary>
    public sealed class VehicleCommands
    {
        /// <summary>Commanded main throttle, 0..1 (engines spool toward it).</summary>
        public double Throttle { get; set; }

        /// <summary>The last stage-request count acted on (see <see cref="ControlInput.StageRequestCount"/>).</summary>
        public int LastStageRequestCount { get; set; }

        /// <summary>The attitude mode in effect last step (a change re-captures the stability-assist hold).</summary>
        public AttitudeMode AttitudeMode { get; set; }

        /// <summary>The attitude stability assist holds (captured on entering the mode or releasing manual input).</summary>
        public QuaternionD HoldAttitude { get; set; } = QuaternionD.Identity;

        /// <summary>The bank angle the entry mode was last commanded, rad (<c>ControlInput.BankAngle</c>; read-outs show it).</summary>
        public double BankAngle { get; set; }

        /// <summary>
        /// The shaped attitude command (<see cref="IAttitudeSlewLimiter"/>): direction, rate, acceleration and time, saved — a load
        /// continues the slew where it was; a step without a commanded attitude lets it lapse and the next starts from the nose.
        /// </summary>
        public SlewCommand Slew { get; set; }

        /// <summary>The attitude loop's disturbance estimate (<see cref="DisturbanceEstimate"/>), saved with the slew.</summary>
        public DisturbanceEstimate Disturbance { get; set; }

        /// <summary>
        /// The commanded engine cut-off instant for this step (<see cref="ControlInput.ShutdownTime"/>), s; NaN for none. Set by
        /// the Control phase every step from the input (a one-step command: not saved).
        /// </summary>
        public double ShutdownTime { get; set; } = double.NaN;

        /// <summary>
        /// The attitude hold's dead-band in force, rad (saved; M6 brief §5): 0 is AUTO (the settings' coasting or pointing value), else
        /// the pilot's choice from <see cref="Flight.ControlInput.DeadBand"/>. Written by the vehicle-system rules from the latest input.
        /// </summary>
        public double DeadBand { get; set; }
    }
}
