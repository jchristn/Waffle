namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A tool that only one test has. It answers with its prepared result, or <c>OK</c>.
    /// </summary>
    public class TestTool
    {
        private string _Name = "";
        private string _Description = "";
        private string? _ParametersSchemaJson = null;

        /// <summary>
        /// Name, with letters, digits and underscores. At most 256 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// What the model is told about the tool. At most 10,000 characters.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = TestLimits.Value(value) ?? ""; }
        }

        /// <summary>
        /// JSON schema of the arguments, as text. Null for a tool without arguments. At most 1,000,000 characters.
        /// </summary>
        public string? ParametersSchemaJson
        {
            get { return _ParametersSchemaJson; }
            set { _ParametersSchemaJson = TestLimits.Text(value); }
        }

        /// <summary>
        /// Whether a call deletes data or publishes something.
        /// </summary>
        public bool Destructive { get; set; } = false;
    }
}
