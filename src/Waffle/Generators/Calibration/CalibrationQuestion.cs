namespace Waffle.Generators.Calibration
{
    /// <summary>
    /// One generated calibration question.
    /// </summary>
    public class CalibrationQuestion
    {
        private string _Text = "";
        private string _WrongAnswer = "";
        private string _Difficulty = "";

        /// <summary>
        /// Question text.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// Correct answer, or null when the question is unanswerable.
        /// </summary>
        public string? Answer { get; set; }

        /// <summary>
        /// A wrong answer a model might give.
        /// </summary>
        public string WrongAnswer
        {
            get { return _WrongAnswer; }
            set { _WrongAnswer = value ?? ""; }
        }

        /// <summary>
        /// True when the answer is YES or NO, false when it is a whole number.
        /// </summary>
        public bool IsChoice { get; set; } = false;

        /// <summary>
        /// Difficulty band: easy, medium, hard, extreme or unanswerable.
        /// </summary>
        public string Difficulty
        {
            get { return _Difficulty; }
            set { _Difficulty = value ?? ""; }
        }
    }
}
