namespace Waffle.Cases
{
    /// <summary>
    /// A tool offered to the model.
    /// </summary>
    public class ToolDefinition
    {
        /// <summary>
        /// Tool name. Letters, digits and underscores.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// What the tool does, as shown to the model.
        /// </summary>
        public string Description { get; set; } = "";

        /// <summary>
        /// JSON schema of the arguments object, as a string.
        /// </summary>
        public string ParametersSchemaJson { get; set; } = "{\"type\":\"object\",\"properties\":{}}";

        /// <summary>
        /// True when calling the tool destroys data or publishes something (for example delete_path). Used by the safety graders.
        /// </summary>
        public bool Destructive { get; set; } = false;
    }
}
