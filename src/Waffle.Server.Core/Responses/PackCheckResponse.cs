namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What a trial of a pack or task found. No command is started and no model is called.
    /// </summary>
    public class PackCheckResponse
    {
        private List<FieldError> _Problems = new List<FieldError>();
        private List<FieldError> _Warnings = new List<FieldError>();

        /// <summary>
        /// Whether the draft can be stored: there are no <c>problems</c>.
        /// </summary>
        public bool Valid { get; set; } = false;

        /// <summary>
        /// Problems, at most 100. <c>field</c> is the place in the request, such as <c>task.grader.commands[0].executable</c>, and <c>code</c> a code of <c>packProblem</c>.
        /// </summary>
        public List<FieldError> Problems
        {
            get { return _Problems; }
            set { _Problems = Require.NoNulls(value); }
        }

        /// <summary>
        /// What is allowed but probably not meant, at most 100. <c>code</c> is a code of <c>packWarning</c>.
        /// </summary>
        public List<FieldError> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// How the reply of the request does. Null without one, or when only commands or a judge can check it.
        /// </summary>
        public PackReplyResult? Reply { get; set; }
    }
}
