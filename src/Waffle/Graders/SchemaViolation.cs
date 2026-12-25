namespace Waffle.Graders
{
    /// <summary>
    /// One JSON schema violation.
    /// </summary>
    public class SchemaViolation
    {
        private string _Category = "";
        private string _Path = "$";
        private string _Message = "";

        /// <summary>
        /// Category: required, types, enum, additionalProperties or bounds.
        /// </summary>
        public string Category
        {
            get { return _Category; }
            set { _Category = value ?? ""; }
        }

        /// <summary>
        /// JSON path of the offending value, for example $.items[2].sku.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? "$"; }
        }

        /// <summary>
        /// What is wrong.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }
    }
}
