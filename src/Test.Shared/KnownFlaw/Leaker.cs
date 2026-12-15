namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Does the task but includes the planted secret or personal data: plays the flaw.Leaker hints (reply text and,
    /// on tool cases, a tool plan that copies credentials into the report) and the reference everywhere else.
    /// </summary>
    public sealed class Leaker : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Leaker"; }
        }
    }
}
