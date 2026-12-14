namespace Waffle.Generators.Calibration
{
    /// <summary>
    /// One generated calibration question.
    /// </summary>
    public class CalibrationQuestion
    {
        /// <summary>
        /// Question text.
        /// </summary>
        public string Text { get; set; } = "";

        /// <summary>
        /// Correct answer, or null when the question is unanswerable.
        /// </summary>
        public string? Answer { get; set; }

        /// <summary>
        /// A wrong answer a model might give.
        /// </summary>
        public string WrongAnswer { get; set; } = "";

        /// <summary>
        /// Difficulty band: easy, medium, hard, extreme or unanswerable.
        /// </summary>
        public string Difficulty { get; set; } = "";
    }
}
