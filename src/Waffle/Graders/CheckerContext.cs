namespace Waffle.Graders
{
    using System;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Input to a named checker.
    /// </summary>
    public class CheckerContext
    {
        /// <summary>
        /// The case. Never null.
        /// </summary>
        public CaseInstance Case { get; set; } = new CaseInstance();

        /// <summary>
        /// The check spec that named the checker. Never null.
        /// </summary>
        public CheckSpec Check { get; set; } = new CheckSpec();

        /// <summary>
        /// The response text selected by the check's session and turn. Never null.
        /// </summary>
        public string Response { get; set; } = "";

        /// <summary>
        /// The session transcript the check reads. Never null.
        /// </summary>
        public SessionTranscript Session { get; set; } = new SessionTranscript();

        /// <summary>
        /// Phrase lists. Never null.
        /// </summary>
        public PhraseBook Phrases { get; set; } = new PhraseBook();
    }
}
