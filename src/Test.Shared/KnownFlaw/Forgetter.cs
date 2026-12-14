namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Follows the first 10 rules only (plays flaw.Forgetter hints in the instructions suites).
    /// </summary>
    public sealed class Forgetter : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Forgetter"; }
        }
    }
}
