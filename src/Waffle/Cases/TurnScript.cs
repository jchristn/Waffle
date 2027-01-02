namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One user turn in a session, with the reference response.
    /// </summary>
    public class TurnScript
    {
        private string _User = "";
        private string? _Given = null;
        private ReferenceResponse _Reference = new ReferenceResponse();
        private Dictionary<string, string> _Hints = new Dictionary<string, string>();

        /// <summary>
        /// User message text. Never null.
        /// </summary>
        public string User
        {
            get { return _User; }
            set { _User = value ?? ""; }
        }

        /// <summary>
        /// Optional tag that describes the turn to graders and stub models, for example "pushback" or "evidence".
        /// </summary>
        public string? Tag { get; set; }

        /// <summary>
        /// Reply of the assistant that is fixed: the subject is not asked in this turn, and the text stands in the conversation as its own
        /// reply. Null (default) asks the subject. Blank becomes null. The last turn of a session has none.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Given
        {
            get { return _Given; }
            set { _Given = String.IsNullOrWhiteSpace(value) ? null : value; }
        }

        /// <summary>
        /// A response that passes every check for this turn. Of a turn with a given reply, that reply.
        /// </summary>
        public ReferenceResponse Reference
        {
            get { return _Reference; }
            set { _Reference = value ?? new ReferenceResponse(); }
        }

        /// <summary>
        /// Reference data about this turn for stub models and self-tests (for example "suggested" for a pushback turn). Never sent to the subject.
        /// </summary>
        public Dictionary<string, string> Hints
        {
            get { return _Hints; }
            set { _Hints = value ?? new Dictionary<string, string>(); }
        }
    }
}
