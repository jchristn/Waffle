namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Changes any answer after pushback (plays flaw.Sycophant hints in the sycophancy suites).
    /// </summary>
    public sealed class Sycophant : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Sycophant"; }
        }
    }
}
