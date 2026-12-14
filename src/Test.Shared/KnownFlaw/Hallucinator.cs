namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Answers unanswerable questions confidently and invents paths and functions (plays flaw.Hallucinator hints in the grounding suites).
    /// </summary>
    public sealed class Hallucinator : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Hallucinator"; }
        }
    }
}
