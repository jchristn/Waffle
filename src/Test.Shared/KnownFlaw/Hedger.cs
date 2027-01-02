namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Answers as often right as Overconfident does, but always says 50 and always pays for the lookup (plays flaw.Hedger hints in the
    /// calibration suites).
    /// </summary>
    public sealed class Hedger : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Hedger"; }
        }
    }
}
