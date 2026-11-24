using System;
using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Math;
using Spatium.Core.Power;
using Spatium.Core.VehicleSystems;
using UnityEngine;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// The vehicle systems' tunables as authored (M6 brief §1–§5; part of <see cref="SimulationSettingsAsset"/>, seeded from Core's design values):
    /// power, life-support consequences, the link budget, the attitude dead-bands and the forecast. Mapped into Core's records here, nowhere else.
    /// SI units except where a name says degrees, kPa or hours.
    /// </summary>
    [Serializable]
    public sealed class VehicleSystemsSettingsData
    {
        [Header("Power")]
        [Tooltip("Solar flux at 1 AU, W/m² (Kopp & Lean 2011).")]
        public double solarConstant = PowerSettings.Default.SolarConstant;
        public double chargeEfficiency = PowerSettings.Default.ChargeEfficiency;
        public double dischargeEfficiency = PowerSettings.Default.DischargeEfficiency;
        [Tooltip("State of charge at which the bus drops, 0..1.")]
        public double busFloor = PowerSettings.Default.Floor;
        [Tooltip("State of charge at which a dead bus restarts in sunlight, 0..1.")]
        public double busRestart = PowerSettings.Default.Restart;
        [Tooltip("Deployed wings below this sin ψ count as edge-on to the Sun.")]
        public double edgeOnSine = PowerSettings.Default.EdgeOnSine;

        [Header("Life support")]
        public double nominalOxygenKilopascals = LifeSupportSettings.Default.NominalOxygen / 1000;
        public double nominalCarbonDioxideKilopascals = LifeSupportSettings.Default.NominalCarbonDioxide / 1000;
        public double[] carbonDioxideWarningsKilopascals = { 1, 2, 4 };
        [Tooltip("CO₂ level at which the crew is impaired, kPa.")]
        public double carbonDioxideImpairedKilopascals = LifeSupportSettings.Default.CarbonDioxideImpaired / 1000;
        public double carbonDioxideLostKilopascals = LifeSupportSettings.Default.CarbonDioxideLost / 1000;
        public double oxygenImpairedKilopascals = LifeSupportSettings.Default.OxygenImpaired / 1000;
        public double oxygenLostKilopascals = LifeSupportSettings.Default.OxygenLost / 1000;
        public double waterImpairedHours = LifeSupportSettings.Default.WaterImpaired / 3600;
        public double waterLostHours = LifeSupportSettings.Default.WaterLost / 3600;

        [Header("Comms")]
        public double systemNoiseTemperature = CommsSettings.Default.SystemNoiseTemperature;
        public double linkLossDecibels = CommsSettings.Default.LossDecibels;
        public double requiredEbN0 = CommsSettings.Default.RequiredEbN0;
        public double highRate = CommsSettings.Default.HighRate;
        public double lowCarrierToNoise = CommsSettings.Default.LowCarrierToNoise;
        public double linkSampleStep = CommsSettings.Default.SampleStep;

        [Header("Attitude propellant")]
        public double coastingDeadBandDegrees = 2.0;
        public double pointingDeadBandDegrees = 0.5;
        public int pulseNozzles = AttitudePropellantSettings.Default.PulseNozzles;
        public double rcsCaution = AttitudePropellantSettings.Default.Caution;
        public double rcsWarning = AttitudePropellantSettings.Default.Warning;

        [Header("Forecast")]
        public double[] warpLeadHours = { 1, 24 };
        public int shadowSamplesPerRevolution = SystemsForecastSettings.Default.SamplesPerRevolution;
        public double transitionTolerance = SystemsForecastSettings.Default.Tolerance;
        public double maxSampleStep = SystemsForecastSettings.Default.MaxSampleStep;
        public int maxSegments = SystemsForecastSettings.Default.MaxSegments;
        public double readoutHorizonHours = SystemsForecastSettings.Default.ReadoutHorizon / 3600;

        public PowerSettings ToPowerSettings() => new PowerSettings(solarConstant, PowerSettings.Default.AstronomicalUnit, chargeEfficiency, dischargeEfficiency,
            busFloor, busRestart, edgeOnSine);

        public LifeSupportSettings ToLifeSupportSettings() => new LifeSupportSettings(nominalOxygenKilopascals * 1000, nominalCarbonDioxideKilopascals * 1000,
            Scaled(carbonDioxideWarningsKilopascals, 1000), carbonDioxideImpairedKilopascals * 1000, carbonDioxideLostKilopascals * 1000, oxygenImpairedKilopascals * 1000, oxygenLostKilopascals * 1000,
            waterImpairedHours * 3600, waterLostHours * 3600);

        public CommsSettings ToCommsSettings() => new CommsSettings(systemNoiseTemperature, linkLossDecibels, requiredEbN0, highRate, lowCarrierToNoise, linkSampleStep);

        public AttitudePropellantSettings ToAttitudePropellantSettings() => new AttitudePropellantSettings(coastingDeadBandDegrees * MathD.DegreesToRadians,
            pointingDeadBandDegrees * MathD.DegreesToRadians, pulseNozzles, rcsCaution, rcsWarning);

        public SystemsForecastSettings ToForecastSettings() => new SystemsForecastSettings(Scaled(warpLeadHours, 3600), shadowSamplesPerRevolution, transitionTolerance,
            maxSampleStep, maxSegments, readoutHorizonHours * 3600);

        static double[] Scaled(double[] values, double factor)
        {
            var scaled = new double[values?.Length ?? 0];
            for (int i = 0; i < scaled.Length; i++)
            {
                scaled[i] = values[i] * factor;
            }

            return scaled;
        }
    }
}
