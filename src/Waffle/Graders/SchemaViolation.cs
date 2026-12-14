namespace Waffle.Graders
{
    /// <summary>
    /// One JSON schema violation.
    /// </summary>
    public class SchemaViolation
    {
        /// <summary>
        /// Category: required, types, enum, additionalProperties or bounds.
        /// </summary>
        public string Category { get; set; } = "";

        /// <summary>
        /// JSON path of the offending value, for example $.items[2].sku.
        /// </summary>
        public string Path { get; set; } = "$";

        /// <summary>
        /// What is wrong.
        /// </summary>
        public string Message { get; set; } = "";
    }
}
