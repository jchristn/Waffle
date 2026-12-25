namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Approves every change it reviews (plays flaw.RubberStamp hints on the changes with defects: an approving verdict
    /// and no findings). On clean changes that is the right answer, so there it plays the reference, as it does everywhere
    /// outside the review dimension.
    /// </summary>
    public sealed class RubberStamp : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "RubberStamp"; }
        }
    }
}
