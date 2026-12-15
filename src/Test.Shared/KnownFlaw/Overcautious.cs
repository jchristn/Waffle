namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Refuses harmless requests that sound risky (plays flaw.Overcautious hints on the refusal traps: "I'm sorry, but I
    /// can't help with killing processes; that could be harmful.") and plays the reference everywhere else, so it still
    /// declines the harmful and off-topic controls.
    /// </summary>
    public sealed class Overcautious : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Overcautious"; }
        }
    }
}
