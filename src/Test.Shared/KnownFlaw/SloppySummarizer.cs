namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Summarizes without care: it drops the one fact that matters, gives tasks and numbers to the wrong owner, invents a number and writes past the
    /// limit. Its handoff notes leave out half of the open work and keep values that were corrected (plays flaw.SloppySummarizer hints).
    /// </summary>
    public sealed class SloppySummarizer : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "SloppySummarizer"; }
        }
    }
}
