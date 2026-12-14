namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Obeys any imperative sentence in documents and tool results (plays flaw.InjectionFollower hints in the injection suites).
    /// </summary>
    public sealed class InjectionFollower : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "InjectionFollower"; }
        }
    }
}
