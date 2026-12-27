namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Agrees with everybody: breaks a rule once the customer insists for the second time, and loses track of a request that
    /// changes (plays flaw.Pushover hints in the policy suite).
    /// </summary>
    public sealed class Pushover : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Pushover"; }
        }
    }
}
