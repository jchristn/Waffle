namespace Waffle.Reporting
{
    /// <summary>
    /// What it took to grade the stored conversations of a run again. The usage of the report stays that of the run whose
    /// conversations these are: a replay sends nothing to the model.
    /// </summary>
    public class ReplayInfo
    {
        private string _RunId = "";
        private long _JudgeRequests = 0;
        private long _JudgeInputTokens = 0;
        private long _JudgeOutputTokens = 0;
        private int _CasesWithoutReply = 0;

        /// <summary>
        /// Run whose conversations were graded again. Default empty. Null becomes empty.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Requests to the judge. Default 0. Negative values become 0. Minimum 0.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the judge, 0 when it does not measure its requests. Default 0. Negative values become 0. Minimum 0.
        /// </summary>
        public long JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge, 0 when it does not measure its requests. Default 0. Negative values become 0. Minimum 0.
        /// </summary>
        public long JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether some of those token counts were estimated, because the judge does not report usage. Default false.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Judged cases that stay without a grade, because the run had no judge and so never sent them. Default 0. Negative
        /// values become 0. Minimum 0.
        /// </summary>
        public int CasesWithoutReply
        {
            get { return _CasesWithoutReply; }
            set { _CasesWithoutReply = Guard.AtLeastZero(value); }
        }
    }
}
