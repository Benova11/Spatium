namespace Spatium.UI.Formatting
{
    /// <summary>
    /// The one formatter service (rules §9; UX spec §7): SI values in, display text out. Each method writes into a
    /// <see cref="FormattedValue"/> and returns true when its text changed; an unchanged quantised value builds no string,
    /// so steady-state frames make no garbage. Unknown or non-finite values show <c>—</c>.
    /// </summary>
    public interface IUnitFormatter
    {
        /// <summary>Distance or altitude: m (0 dp) below 10 km, km (1 dp; 0 dp from 10 000 km), Mm (1 dp) from 100 000 km.</summary>
        bool Distance(double metres, FormattedValue into);

        /// <summary>A signed distance (the STOP clearance, UX gate S6 blocker 1): as <see cref="Distance"/> with an explicit <c>+</c>.</summary>
        bool SignedDistance(double metres, FormattedValue into);

        /// <summary>
        /// An entry distance (RNG, XR, PRED, the chutes' heights — UX gate S6): m (0 dp) below 1 km, km (1 dp) from 1 km, no hysteresis — the
        /// same metres read the same on every panel.
        /// </summary>
        bool EntryDistance(double metres, FormattedValue into);

        /// <summary>A round distance (the map scale bar): the <see cref="Distance"/> units, 0 dp — <c>10 000 km</c>.</summary>
        bool RoundDistance(double metres, FormattedValue into);

        /// <summary>Distance in whole kilometres (alert texts).</summary>
        bool Kilometres(double metres, FormattedValue into);

        /// <summary>Speed: m/s (1 dp) below 10 000 m/s, else km/s (2 dp).</summary>
        bool Speed(double metresPerSecond, FormattedValue into);

        /// <summary>A signed rate (vertical speed): as <see cref="Speed"/> with an explicit <c>+</c>.</summary>
        bool SignedSpeed(double metresPerSecond, FormattedValue into);

        /// <summary>Δv: always m/s, 0 dp.</summary>
        /// <summary>A node's Δv component (planning UX §3.4): signed, 1 dp, m/s — <c>+3 141.2</c>.</summary>
        bool DeltaVComponent(double metresPerSecond, FormattedValue into);

        bool DeltaV(double metresPerSecond, FormattedValue into);

        /// <summary>A duration ahead: <c>12m 40s</c>, <c>1h 08m 44s</c>, <c>2d 04h 13m</c>.</summary>
        bool TimeTo(double seconds, FormattedValue into);

        /// <summary>Mission elapsed time: <c>T+ 00:12:41</c>, <c>T+ 2d 04:13:09</c>; NaN gives <c>T+ —</c>.</summary>
        bool MissionClock(double seconds, FormattedValue into);

        /// <summary>Mission elapsed time to the minute (the save list, living-vehicle UX §11.3): <c>T+ 3d 01:49</c>, <c>T+ 00:12</c>; NaN <c>T+ —</c>.</summary>
        bool MissionClockMinutes(double seconds, FormattedValue into);

        /// <summary>
        /// When a save was written, in the player's local time (UX §11.3): <c>today 14:02</c>, <c>yesterday 22:10</c>, else <c>2026-11-20 09:15</c>;
        /// <c>—</c> for an unknown time (a damaged file).
        /// </summary>
        bool SavedAt(System.DateTime savedUtc, System.DateTime nowLocal, FormattedValue into);

        /// <summary>
        /// UTC calendar time from simulation (TT) seconds since J2000, less TT − UTC
        /// (<see cref="Spatium.Gameplay.Bodies.TimeScales.TerrestrialMinusUtcSeconds"/>): <c>2027-03-14 09:12:41</c>, unit <c>UTC</c>.
        /// </summary>
        bool Utc(double secondsSinceJ2000, FormattedValue into);

        /// <summary>UTC time of day, as <see cref="Utc"/> without the date: <c>09:12:41</c>, unit <c>UTC</c> (the cockpit timer before launch).</summary>
        bool UtcTimeOfDay(double secondsSinceJ2000, FormattedValue into);

        /// <summary>Heading, 0–360°: <c>091.2</c>.</summary>
        bool Heading(double radians, FormattedValue into);

        /// <summary>Pitch, signed, two integer digits: <c>+04.3</c>.</summary>
        bool Pitch(double radians, FormattedValue into);

        /// <summary>Roll, signed, three integer digits: <c>−000.4</c>.</summary>
        bool Roll(double radians, FormattedValue into);

        /// <summary>Inclination, 2 dp, unit <c>deg</c>.</summary>
        bool Inclination(double radians, FormattedValue into);

        /// <summary>A 0..1 fraction as a whole percentage, unit <c>%</c>.</summary>
        bool Percent(double fraction, FormattedValue into);

        /// <summary>A dimensionless ratio, 2 dp (TWR).</summary>
        bool Ratio(double value, FormattedValue into);

        /// <summary>Acceleration in standard gravities, 2 dp, unit <c>g</c>.</summary>
        bool Gravities(double metresPerSecondSquared, FormattedValue into);

        /// <summary>Thrust: kN (0 dp) below 10 000 kN, else MN (2 dp) (vehicle-assembly UX §14).</summary>
        bool Thrust(double newtons, FormattedValue into);

        /// <summary>A Mach number, 2 dp, no unit: <c>0.87</c>, <c>2.31</c>.</summary>
        bool Mach(double mach, FormattedValue into);

        /// <summary>Dynamic pressure in kPa, 1 dp: <c>32.4 kPa</c>.</summary>
        bool DynamicPressure(double pascals, FormattedValue into);

        /// <summary>An angle in degrees, 1 dp, unit <c>deg</c> (angle of attack): <c>6.4 deg</c>.</summary>
        bool Degrees(double radians, FormattedValue into);

        /// <summary>A flight-path angle, signed, 2 dp, unit <c>deg</c> (UX return-and-entry §7.1: <c>−6.38 deg</c>).</summary>
        bool FlightPathAngle(double radians, FormattedValue into);

        /// <summary>Heat flux in MW/m², 2 dp: <c>2.31 MW/m²</c>.</summary>
        bool HeatFlux(double wattsPerSquareMetre, FormattedValue into);

        /// <summary>Heat load in kJ/cm², 1 dp: <c>18.2 kJ/cm²</c>.</summary>
        bool HeatLoad(double joulesPerSquareMetre, FormattedValue into);

        /// <summary>A temperature in kelvin, 0 dp: <c>318 K</c>.</summary>
        bool Temperature(double kelvin, FormattedValue into);

        /// <summary>A warp rate: <c>×1 000</c>.</summary>
        bool WarpRate(double rate, FormattedValue into);

        /// <summary>Mass (vehicle-assembly UX §14): kg (0 dp) below 1 000 kg, t (2 dp) below 100 t, else t (1 dp).</summary>
        bool Mass(double kilograms, FormattedValue into);

        /// <summary>A length or height: m, 2 dp below 10 m, else 1 dp.</summary>
        bool Length(double metres, FormattedValue into);

        /// <summary>A standard diameter as written (<c>1.25</c>, <c>3.7</c>, <c>9</c>), unit <c>m</c>.</summary>
        bool Diameter(double metres, FormattedValue into);

        /// <summary>Specific impulse, s, 0 dp.</summary>
        bool Isp(double seconds, FormattedValue into);

        /// <summary>Mass flow, kg/s, 1 dp.</summary>
        bool MassFlow(double kilogramsPerSecond, FormattedValue into);

        /// <summary>A whole count, grouped, no unit (part counts).</summary>
        bool Count(double count, FormattedValue into);

        /// <summary>A warp ladder rung's short label (<c>1k</c>, <c>1M</c>). Allocates; for building the ladder once.</summary>
        string WarpRung(double rate);

        // The living vehicle (S6 T6; UX living-vehicle §2.6).
        /// <summary>Electrical power, kW 2 dp (<c>4.16 kW</c>).</summary>
        bool Power(double watts, FormattedValue into);

        /// <summary>Net electrical power, kW 2 dp signed (<c>+1.24 kW</c>, <c>−1.30 kW</c>).</summary>
        bool PowerSigned(double watts, FormattedValue into);

        /// <summary>A cabin partial pressure, kPa 1 dp.</summary>
        bool PartialPressure(double pascals, FormattedValue into);

        /// <summary>A consumable's or attitude propellant's mass: kg, 1 dp under 100 kg, whole above.</summary>
        bool Consumable(double kilograms, FormattedValue into);

        /// <summary>A slow propellant rate: kg/d 1 dp; kg/h 1 dp from 24 kg/d.</summary>
        bool PropellantRate(double kilogramsPerSecond, FormattedValue into);

        /// <summary>A dead-band, deg 1 dp.</summary>
        bool DeadBand(double radians, FormattedValue into);

        /// <summary>One-way light time, s 2 dp.</summary>
        bool LightTime(double seconds, FormattedValue into);

        /// <summary>The time-to family's short form, the two largest units (<c>4d 23h</c>, <c>3h 40m</c>, <c>42m</c>, <c>35s</c>).</summary>
        bool TimeToShort(double seconds, FormattedValue into);

        // Hall systems (S6 T6): UX living-vehicle §2.6, §8.1.

        /// <summary>A rated power, kW, 2 dp, unsigned (<c>4.16 kW</c>).</summary>
        bool RatedPower(double watts, FormattedValue into);

        /// <summary>Energy, kWh, 1 dp (<c>10.5 kWh</c>).</summary>
        bool Energy(double joules, FormattedValue into);

        /// <summary>A design endurance in days, 1 dp, unit <c>d</c> (<c>12.2 d</c>; hall only).</summary>
        bool EnduranceDays(double days, FormattedValue into);

        /// <summary>A design duration to the whole minute, floored: <c>1d 06h</c>, <c>5h 36m</c>, <c>46m</c> (hall only).</summary>
        bool EnduranceTime(double seconds, FormattedValue into);
    }
}
