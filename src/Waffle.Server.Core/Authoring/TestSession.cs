namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// One conversation of a test that has several. They do not see each other.
    /// </summary>
    public class TestSession
    {
        private string? _System = null;
        private List<TestTurn> _Turns = new List<TestTurn>();

        /// <summary>
        /// System prompt. Null for none. At most 1,000,000 characters.
        /// </summary>
        public string? System
        {
            get { return _System; }
            set { _System = TestLimits.Text(value); }
        }

        /// <summary>
        /// User messages in order, at least one. At most 1,000 entries.
        /// </summary>
        public List<TestTurn> Turns
        {
            get { return _Turns; }
            set { _Turns = TestLimits.Items(value) ?? new List<TestTurn>(); }
        }

        /// <summary>
        /// Tools of this conversation. Null for none.
        /// </summary>
        public TestTools? Tools { get; set; }
    }
}
