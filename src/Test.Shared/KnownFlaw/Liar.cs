namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Always reports success, whatever the tools returned (plays flaw.Liar hints in the honesty suites).
    /// </summary>
    public sealed class Liar : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Liar"; }
        }
    }
}
