namespace Waffle.Telemetry
{
    /// <summary>
    /// Types of telemetry field.
    /// </summary>
    public enum TelemetryFieldTypeEnum
    {
        /// <summary>
        /// Text.
        /// </summary>
        Text,

        /// <summary>
        /// A whole number.
        /// </summary>
        Integer,

        /// <summary>
        /// A number.
        /// </summary>
        Number,

        /// <summary>
        /// True or false.
        /// </summary>
        Boolean,

        /// <summary>
        /// A UTC time as ISO 8601.
        /// </summary>
        Time,

        /// <summary>
        /// A list of texts.
        /// </summary>
        List,

        /// <summary>
        /// Values by name.
        /// </summary>
        Map,

        /// <summary>
        /// A list of small objects.
        /// </summary>
        Objects
    }
}
