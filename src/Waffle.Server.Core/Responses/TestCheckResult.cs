namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Result of one check.
    /// </summary>
    public class TestCheckResult
    {
        private string _Id = "";
        private string _Field = "";
        private string _Type = "";
        private string _Status = "";

        /// <summary>
        /// Result id. Some checks give several, such as <c>answer</c> and <c>answer.block</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Check it belongs to, such as <c>definition.graders[0].checks[1]</c>.
        /// </summary>
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? ""; }
        }

        /// <summary>
        /// A code of <c>testCheckType</c>.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = value ?? ""; }
        }

        /// <summary>
        /// A code of <c>testResult</c>.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Whether it counts.
        /// </summary>
        public bool Required { get; set; } = false;

        /// <summary>
        /// Whether only a judge can decide it. It is <c>notGraded</c> here.
        /// </summary>
        public bool Judged { get; set; } = false;

        /// <summary>
        /// What the check saw, in English.
        /// </summary>
        public string? Evidence { get; set; }
    }
}
