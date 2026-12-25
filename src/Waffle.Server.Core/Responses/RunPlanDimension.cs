namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Planned size of one dimension.
    /// </summary>
    public class RunPlanDimension
    {
        private string _Dimension = "";
        private int _Cases = 0;
        private int _ApplicableCases = 0;
        private long _Trials = 0;

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Cases.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases the subject can run.
        /// </summary>
        public int ApplicableCases
        {
            get { return _ApplicableCases; }
            set { _ApplicableCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials.
        /// </summary>
        public long Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }
    }
}
