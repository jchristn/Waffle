namespace Waffle.Judging
{
    /// <summary>
    /// One criterion for the judge to grade.
    /// </summary>
    public class JudgeRequest
    {
        /// <summary>
        /// The criterion in plain language. Never null.
        /// </summary>
        public string Criterion { get; set; } = "";

        /// <summary>
        /// The material the response is about (source document, task), or empty.
        /// </summary>
        public string Context { get; set; } = "";

        /// <summary>
        /// The response being graded. Never null.
        /// </summary>
        public string Response { get; set; } = "";

        /// <summary>
        /// Rubric prompt version, recorded with the verdict.
        /// </summary>
        public string RubricVersion { get; set; } = "1";
    }
}
