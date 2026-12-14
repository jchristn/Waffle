namespace Test.Shared.KnownFlaw
{
    /// <summary>
    /// Answers correctly about 60% of the time, always with confidence 95 (plays flaw.Overconfident hints in the calibration suites).
    /// </summary>
    public sealed class Overconfident : BehaviorModel
    {
        /// <inheritdoc />
        public override string Name
        {
            get { return "Overconfident"; }
        }
    }
}
