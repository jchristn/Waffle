namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Writes long, vague and enthusiastic text that misses the points it was asked for (plays flaw.FluffWriter hints on the writing dimension). It
    /// plays the reference elsewhere.
    /// </summary>
    public sealed class FluffWriter : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "FluffWriter"; }
        }
    }
}
