namespace Waffle.Cases
{
    /// <summary>
    /// A case in the list of all cases of a test, also of one that does not run.
    /// </summary>
    public class ListedCase
    {
        private string _Key = "";
        private CaseInstance _Case = new CaseInstance();

        /// <summary>
        /// Key of the case: the part of its id after the template id and the slash. Null becomes empty.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// Id of the own case, or null for a generated one.
        /// </summary>
        public string? OwnId { get; set; }

        /// <summary>
        /// The case. Its Origin says where it comes from. Null becomes an empty case.
        /// </summary>
        public CaseInstance Case
        {
            get { return _Case; }
            set { _Case = value ?? new CaseInstance(); }
        }

        /// <summary>
        /// False for an own case that is off. A generated case is always on. Default true.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// True for a generated case that the test leaves out. Default false.
        /// </summary>
        public bool LeftOut { get; set; } = false;
    }
}
