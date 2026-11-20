using System.Collections.Generic;
using Spatium.Core.Contact;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using UnityEngine;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The simulation's tunables as an asset (rules §9): the home of the loop, rails, contact and attitude-controller
    /// numbers and the pad's flat ground. A new asset is seeded from Core's design values (<c>…Settings.Default</c>); the
    /// asset is then the one place to change them. Mapped into Core's plain settings records here, nowhere else. SI units.
    /// </summary>
    [CreateAssetMenu(menuName = "Spatium/Config/Simulation", fileName = "SimulationSettings")]
    public sealed class SimulationSettingsAsset : ScriptableObject
    {
        [Header("Loop")]
        [Tooltip("The fixed integration step, s.")]
        [SerializeField] double _fixedStep = SimulationSettings.Default.FixedStep;
        [Tooltip("The most fixed steps (or rails jumps) one frame may take.")]
        [SerializeField] int _maxStepsPerFrame = SimulationSettings.Default.MaxStepsPerFrame;
        [Tooltip("Warp rates allowed off rails, ascending from 1.")]
        [SerializeField] double[] _physicsWarpRates = ToArray(SimulationSettings.Default.PhysicsWarpRates);
        [Tooltip("Further warp rates allowed only when everything is on rails, ascending.")]
        [SerializeField] double[] _railsWarpRates = ToArray(SimulationSettings.Default.RailsWarpRates);

        [Header("Rails")]
        [Tooltip("A pointing hold must be within this angle of its target before the vehicle goes on rails, rad.")]
        [SerializeField] double _railsAttitudeTolerance = RailsSettings.Default.AttitudeTolerance;
        [Tooltip("…and turning slower than this, rad/s.")]
        [SerializeField] double _railsAngularRateTolerance = RailsSettings.Default.AngularRateTolerance;
        [Tooltip("Above an airless body, the coasting floor sits this far above its highest ground, m.")]
        [SerializeField] double _railsSurfaceMargin = RailsSettings.Default.SurfaceMargin;
        [Tooltip("A vehicle descending within this distance above its floor counts as at the floor, m.")]
        [SerializeField] double _railsBoundaryTolerance = RailsSettings.Default.BoundaryTolerance;

        [Header("Contact")]
        [Tooltip("Impact speed relative to the surface above which a vehicle is destroyed, m/s.")]
        [SerializeField] double _destructionSpeed = ContactSettings.Default.DestructionSpeed;
        [Tooltip("How far below the ground the lowest point must be before contact counts, m.")]
        [SerializeField] double _penetrationTolerance = ContactSettings.Default.PenetrationTolerance;

        [Header("Attitude controller")]
        [Tooltip("Attitude error at which the proportional demand alone uses the full torque of the weakest axis, rad.")]
        [SerializeField] double _saturationAngle = AttitudeControllerSettings.Default.SaturationAngle;
        [Tooltip("Upper bound on the loop's natural frequency, rad/s.")]
        [SerializeField] double _maxNaturalFrequency = AttitudeControllerSettings.Default.MaxNaturalFrequency;

        [Header("Terrain")]
        [Tooltip("Radius of the pad's flat ground around each launch site, m.")]
        [SerializeField] double _padRadius = 200.0;

        /// <summary>Radius of the pad's flat ground around each launch site, m.</summary>
        public double PadRadius => _padRadius;

        public SimulationSettings ToSimulationSettings() =>
            new SimulationSettings(_fixedStep, _maxStepsPerFrame, _physicsWarpRates, _railsWarpRates);

        public RailsSettings ToRailsSettings() =>
            new RailsSettings(_railsAttitudeTolerance, _railsAngularRateTolerance, _railsSurfaceMargin, _railsBoundaryTolerance);

        public ContactSettings ToContactSettings() => new ContactSettings(_destructionSpeed, _penetrationTolerance);

        public AttitudeControllerSettings ToAttitudeControllerSettings() =>
            new AttitudeControllerSettings(_saturationAngle, _maxNaturalFrequency);

        static double[] ToArray(IReadOnlyList<double> values)
        {
            var array = new double[values.Count];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = values[i];
            }

            return array;
        }
    }
}
