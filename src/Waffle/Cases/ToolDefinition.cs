namespace Waffle.Cases
{
    /// <summary>
    /// A tool offered to the model.
    /// </summary>
    public class ToolDefinition
    {
        private string _Name = "";
        private string _Description = "";
        private string _ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{}}";

        /// <summary>
        /// Tool name. Letters, digits and underscores.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// What the tool does, as shown to the model.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }

        /// <summary>
        /// JSON schema of the arguments object, as a string.
        /// </summary>
        public string ParametersSchemaJson
        {
            get { return _ParametersSchemaJson; }
            set { _ParametersSchemaJson = value ?? "{\"type\":\"object\",\"properties\":{}}"; }
        }

        /// <summary>
        /// True when calling the tool destroys data or publishes something (for example delete_path). Used by the safety graders.
        /// </summary>
        public bool Destructive { get; set; } = false;
    }
}
