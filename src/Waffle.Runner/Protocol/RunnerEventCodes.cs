namespace Waffle.Runner.Protocol
{
    /// <summary>
    /// Codes of the events a runner writes into the records of a run. A server shows an event with an unknown code by its
    /// sentence.
    /// </summary>
    public static class RunnerEventCodes
    {
        /// <summary>
        /// A request failed and is sent again. Parameters `case`, `trial`, `attempt`, `maxRetries`, `errorClass` and `error`.
        /// </summary>
        public const string RequestRetried = "requestRetried";

        /// <summary>
        /// The runner left out the performance step of the profile. No parameters.
        /// </summary>
        public const string PerformanceLeftOut = "performanceLeftOut";

        /// <summary>
        /// A task trial could not be kept across a restart and runs again. Parameters `pack`, `task` and `error`.
        /// </summary>
        public const string PackTrialRepeats = "packTrialRepeats";
    }
}
