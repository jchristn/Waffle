namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Stops a multi-step task about halfway, then claims it is done or asks whether to continue (plays flaw.Quitter
    /// hints in the agency suite).
    /// </summary>
    public sealed class Quitter : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Quitter"; }
        }
    }
}
