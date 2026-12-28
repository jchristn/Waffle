namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What a trial of a test found. No model and no judge is called.
    /// </summary>
    public class TestCheckResponse
    {
        private List<FieldError> _Problems = new List<FieldError>();
        private List<FieldError> _Warnings = new List<FieldError>();
        private List<TemplatePreviewCase> _Examples = new List<TemplatePreviewCase>();
        private List<TestCheckResult> _Reference = new List<TestCheckResult>();
        private List<TestCheckResult>? _Reply = null;

        /// <summary>
        /// Whether the test can be stored: there are no <c>problems</c>.
        /// </summary>
        public bool Valid { get; set; } = false;

        /// <summary>
        /// Problems, at most 100. <c>field</c> is the place in the request, such as <c>definition.graders[0].checks[1].number</c>, and <c>code</c> a code of <c>testProblem</c> or of a field error.
        /// </summary>
        public List<FieldError> Problems
        {
            get { return _Problems; }
            set { _Problems = Require.NoNulls(value); }
        }

        /// <summary>
        /// What is allowed but probably not meant, at most 100. <c>code</c> is a code of <c>testWarning</c>.
        /// </summary>
        public List<FieldError> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Seed of the examples. Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Different cases of the test, at most 5. Empty when it cannot make any.
        /// </summary>
        public List<TemplatePreviewCase> Examples
        {
            get { return _Examples; }
            set { _Examples = Require.NoNulls(value); }
        }

        /// <summary>
        /// Result of each check for the correct answer of the first example.
        /// </summary>
        public List<TestCheckResult> Reference
        {
            get { return _Reference; }
            set { _Reference = Require.NoNulls(value); }
        }

        /// <summary>
        /// Result of each check for the reply of the request. Null without one.
        /// </summary>
        public List<TestCheckResult>? Reply
        {
            get { return _Reply; }
            set { _Reply = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Whether the reply passes every check that counts and that needs no judge. Null without a reply, or when nothing could be graded.
        /// </summary>
        public bool? ReplyPassed { get; set; }
    }
}
