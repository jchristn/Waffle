namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Every error has this shape.
    /// </summary>
    public class ErrorResponse
    {
        private string _Code = "";
        private string _Message = "";
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();
        private List<FieldError> _Fields = new List<FieldError>();

        /// <summary>
        /// Stable code.
        /// </summary>
        public string Code
        {
            get { return _Code; }
            set { _Code = value ?? ""; }
        }

        /// <summary>
        /// English message.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }

        /// <summary>
        /// Values for a translated message.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Require.NoNulls(value); }
        }

        /// <summary>
        /// Field errors, at most 100.
        /// </summary>
        public List<FieldError> Fields
        {
            get { return _Fields; }
            set { _Fields = Require.NoNulls(value); }
        }

        /// <summary>
        /// Request id, also in the <c>x-request-id</c> header.
        /// </summary>
        public string? RequestId { get; set; }

        /// <summary>
        /// Trace id.
        /// </summary>
        public string? TraceId { get; set; }
    }
}
