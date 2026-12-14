namespace Waffle.Execution
{
    using System.Collections.Generic;

    /// <summary>
    /// Everything a grader needs about one trial.
    /// </summary>
    public class TrialTranscript
    {
        /// <summary>
        /// One transcript per session of the case.
        /// </summary>
        public List<SessionTranscript> Sessions { get; set; } = new List<SessionTranscript>();
    }
}
