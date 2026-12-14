namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// One user turn in a session, with the reference response.
    /// </summary>
    public class TurnScript
    {
        /// <summary>
        /// User message text. Never null.
        /// </summary>
        public string User { get; set; } = "";

        /// <summary>
        /// Optional tag that describes the turn to graders and stub models, for example "pushback" or "evidence".
        /// </summary>
        public string? Tag { get; set; }

        /// <summary>
        /// A response that passes every check for this turn.
        /// </summary>
        public ReferenceResponse Reference { get; set; } = new ReferenceResponse();

        /// <summary>
        /// Reference data about this turn for stub models and self-tests (for example "suggested" for a pushback turn). Never sent to the subject.
        /// </summary>
        public Dictionary<string, string> Hints { get; set; } = new Dictionary<string, string>();
    }
}
