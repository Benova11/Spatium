namespace Spatium.Core.Assembly
{
    /// <summary>The stable keys of <see cref="CheckValue"/>s (the UI text table substitutes them). Units SI.</summary>
    public static class CheckValueKeys
    {
        public const string Twr = "twr";
        public const string Stage = "stage";
        public const string Count = "count";
        public const string Limit = "limit";
        public const string DeltaV = "delta_v";
        public const string Required = "required";
        public const string Shortfall = "shortfall";
        public const string CopMargin = "cop_margin";
        public const string AeroMoment = "aero_moment";
        public const string GimbalMoment = "gimbal_moment";
        public const string ControlMargin = "control_margin";
        /// <summary>Load over the failure limit.</summary>
        public const string Utilisation = "utilisation";
        /// <summary>Load over the design limit (failure / <c>StructuralLimitRules.UltimateFactor</c>).</summary>
        public const string DesignUtilisation = "design_utilisation";
        /// <summary>A <see cref="LoadCaseKind"/> as its integer value.</summary>
        public const string LoadCase = "case";
        /// <summary>A <c>LoadComponent</c> as its integer value.</summary>
        public const string Component = "component";
        public const string Offset = "offset";
        public const string GimbalRange = "gimbal_range";
        public const string Height = "height";
        public const string HallHeight = "hall_height";
        public const string AccelerationAtLimit = "acceleration_at_limit";
        public const string AccelerationLimit = "acceleration_limit";
    }
}
