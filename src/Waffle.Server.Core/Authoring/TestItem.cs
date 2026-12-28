namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// A thing the answer should or should not name.
    /// </summary>
    public class TestItem
    {
        private string _Id = "";
        private List<string> _Keywords = new List<string>();
        private List<TestLocation>? _Locations = null;
        private List<string>? _PlaceKeywords = null;
        private string? _Description = null;

        /// <summary>
        /// Item id, unique in the check. At most 256 characters.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// Any of them names the item. <c>a|b</c> is either, and <c>re:</c> starts a regular expression. At most 1,000 entries.
        /// </summary>
        public List<string> Keywords
        {
            get { return _Keywords; }
            set { _Keywords = TestLimits.Texts(value, TestLimits.MaxText) ?? new List<string>(); }
        }

        /// <summary>
        /// Right places in the code. Only with <c>review</c>. At most 1,000 entries.
        /// </summary>
        public List<TestLocation>? Locations
        {
            get { return _Locations; }
            set { _Locations = TestLimits.Items(value); }
        }

        /// <summary>
        /// Words that count only in a finding at one of the places. At most 1,000 entries.
        /// </summary>
        public List<string>? PlaceKeywords
        {
            get { return _PlaceKeywords; }
            set { _PlaceKeywords = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// What the item is, in words for people. Nothing is graded with it. Null for none. At most 10,000 characters.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = TestLimits.Value(value); }
        }
    }
}
