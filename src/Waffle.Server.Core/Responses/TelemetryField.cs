namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A recorded field.
    /// </summary>
    public class TelemetryField
    {
        private string _Name = "";
        private string _RecordKind = "";
        private string _Type = "";
        private string _Description = "";
        private string _Sensitivity = "";

        /// <summary>
        /// Field name as returned by this API.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Kind of record.
        /// </summary>
        public string RecordKind
        {
            get { return _RecordKind; }
            set { _RecordKind = value ?? ""; }
        }

        /// <summary>
        /// <c>text</c>, <c>integer</c>, <c>number</c>, <c>boolean</c>, <c>time</c>, <c>list</c>, <c>map</c> or <c>json</c>.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = value ?? ""; }
        }

        /// <summary>
        /// Unit.
        /// </summary>
        public string? Unit { get; set; }

        /// <summary>
        /// Description.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }

        /// <summary>
        /// <c>content</c> when it may hold private text, otherwise <c>none</c>.
        /// </summary>
        public string Sensitivity
        {
            get { return _Sensitivity; }
            set { _Sensitivity = value ?? ""; }
        }
    }
}
