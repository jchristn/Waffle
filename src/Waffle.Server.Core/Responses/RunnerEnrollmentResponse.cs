namespace Waffle.Server.Core.Responses
{
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A one-time token, shown only here.
    /// </summary>
    public class RunnerEnrollmentResponse
    {
        private RunnerEnrollment _Enrollment = new RunnerEnrollment();
        private string _Token = "";

        /// <summary>
        /// Enrollment.
        /// </summary>
        public RunnerEnrollment Enrollment
        {
            get { return _Enrollment; }
            set { _Enrollment = Require.NotNull(value); }
        }

        /// <summary>
        /// Token for <c>waffle runner enroll</c>.
        /// </summary>
        public string Token
        {
            get { return _Token; }
            set { _Token = value ?? ""; }
        }
    }
}
