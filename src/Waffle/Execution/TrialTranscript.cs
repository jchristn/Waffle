namespace Waffle.Execution
{
    using System.Collections.Generic;

    /// <summary>
    /// Everything a grader needs about one trial.
    /// </summary>
    public class TrialTranscript
    {
        private List<SessionTranscript> _Sessions = new List<SessionTranscript>();

        /// <summary>
        /// One transcript per session of the case.
        /// </summary>
        public List<SessionTranscript> Sessions
        {
            get { return _Sessions; }
            set { _Sessions = value ?? new List<SessionTranscript>(); }
        }
    }
}
