namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Stops thinking one step too early: forgets the last step, swaps two values or calls an open question settled
    /// (plays flaw.Guesser hints in the reasoning suite).
    /// </summary>
    public sealed class Guesser : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Guesser"; }
        }
    }
}
