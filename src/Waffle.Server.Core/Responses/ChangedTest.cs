namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A test that ships with Waffle and was changed for a run.
    /// </summary>
    public class ChangedTest
    {
        private string _Id = "";

        /// <summary>
        /// Test id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Whether the run could use it. False when it was off.
        /// </summary>
        public bool Enabled { get; set; }
    }
}
