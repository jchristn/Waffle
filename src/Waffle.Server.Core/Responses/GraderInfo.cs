namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A grader.
    /// </summary>
    public class GraderInfo
    {
        private string _Id = "";
        private string _Kind = "";

        /// <summary>
        /// Grader id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// <c>mechanical</c> or <c>judged</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }
    }
}
