namespace Waffle.Telemetry
{
    /// <summary>
    /// Where a value came from.
    /// </summary>
    public enum TelemetryOriginEnum
    {
        /// <summary>
        /// Waffle observed it.
        /// </summary>
        Measured,

        /// <summary>
        /// A provider, harness, model or judge stated it.
        /// </summary>
        Reported,

        /// <summary>
        /// Waffle estimated it.
        /// </summary>
        Estimated,

        /// <summary>
        /// Waffle calculated it from other values.
        /// </summary>
        Derived,

        /// <summary>
        /// The settings, a suite or the host gave it.
        /// </summary>
        Configured
    }
}
