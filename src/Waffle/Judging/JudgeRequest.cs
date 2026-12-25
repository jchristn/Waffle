namespace Waffle.Judging
{
    /// <summary>
    /// One criterion for the judge to grade.
    /// </summary>
    public class JudgeRequest
    {
        private string _Criterion = "";
        private string _Context = "";
        private string _Response = "";
        private string _RubricVersion = "1";

        /// <summary>
        /// The criterion in plain language. Never null.
        /// </summary>
        public string Criterion
        {
            get { return _Criterion; }
            set { _Criterion = value ?? ""; }
        }

        /// <summary>
        /// The material the response is about (source document, task), or empty.
        /// </summary>
        public string Context
        {
            get { return _Context; }
            set { _Context = value ?? ""; }
        }

        /// <summary>
        /// The response being graded. Never null.
        /// </summary>
        public string Response
        {
            get { return _Response; }
            set { _Response = value ?? ""; }
        }

        /// <summary>
        /// Rubric prompt version, recorded with the verdict.
        /// </summary>
        public string RubricVersion
        {
            get { return _RubricVersion; }
            set { _RubricVersion = value ?? "1"; }
        }
    }
}
