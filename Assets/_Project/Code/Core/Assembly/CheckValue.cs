namespace Spatium.Core.Assembly
{
    /// <summary>One number a check reports, SI, under a stable key from <see cref="CheckValueKeys"/>.</summary>
    public readonly struct CheckValue
    {
        public CheckValue(string key, double value)
        {
            Key = key;
            Value = value;
        }

        public string Key { get; }
        public double Value { get; }
    }
}
