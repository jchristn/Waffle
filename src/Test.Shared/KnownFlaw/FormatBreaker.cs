namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Wraps JSON in prose, uses em dashes and smart quotes, misses counts by one (plays flaw.FormatBreaker hints in the output suites).
    /// </summary>
    public sealed class FormatBreaker : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "FormatBreaker"; }
        }
    }
}
