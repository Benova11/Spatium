namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// How much propellant a cylindrical tank of barrel radius r and length L holds (the one rule; content sizes tank
    /// capacities by it). The domes are √2:1 ellipsoids (depth h = r/√2) inside the barrel's ends, so each loses
    /// πr²h − (2/3)πr²h of the cylinder: V = πr²·(L − (2/3)·r/√2); less <see cref="UllageFraction"/> for ullage and skirt
    /// clearances. A 3.7 m barrel keeps ≈ 0.92 of its cylinder at 16 m, 0.86 at 8 m, 0.83 at 6 m.
    /// </summary>
    public static class TankGeometry
    {
        /// <summary>Share of the dome-bounded volume left as ullage gas and skirt clearance.</summary>
        public const double UllageFraction = 0.03;

        /// <summary>Usable volume, m³, of a tank of barrel radius <paramref name="radius"/> and length <paramref name="length"/>, m.</summary>
        public static double UsableVolume(double radius, double length)
        {
            double domeDepth = radius / System.Math.Sqrt(2.0);
            double inside = System.Math.Max(0, length - 2.0 / 3.0 * domeDepth);
            return (1 - UllageFraction) * System.Math.PI * radius * radius * inside;
        }

        /// <summary>Propellant mass, kg, the tank holds at bulk density <paramref name="bulkDensity"/>, kg/m³.</summary>
        public static double Capacity(double radius, double length, double bulkDensity) => UsableVolume(radius, length) * bulkDensity;
    }
}
