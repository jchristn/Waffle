namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// What a tool does with the simulated files, for a tool whose result depends on them. A prepared result comes first.
    /// </summary>
    public class TestToolAction
    {
        private string _Tool = "";
        private string _Kind = "read";
        private string? _WhenArgumentContains = null;
        private string? _WhenArgumentMissing = null;
        private Dictionary<string, string>? _Where = null;
        private string? _Path = null;
        private List<string>? _Fields = null;
        private Dictionary<string, string>? _Set = null;
        private Dictionary<string, string>? _Append = null;
        private string? _NewId = null;
        private List<TestToolRule>? _Rules = null;
        private string? _Success = null;

        /// <summary>
        /// Tool. At most 256 characters.
        /// </summary>
        public string Tool
        {
            get { return _Tool; }
            set { _Tool = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// What it does with the simulated files, a code of <c>testToolAction</c>. Default <c>read</c>. At most 256 characters.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = TestLimits.Name(value) ?? "read"; }
        }

        /// <summary>
        /// Use it only when the arguments contain this text. At most 10,000 characters.
        /// </summary>
        public string? WhenArgumentContains
        {
            get { return _WhenArgumentContains; }
            set { _WhenArgumentContains = TestLimits.Value(value); }
        }

        /// <summary>
        /// Use it only when the call lacks the argument with this name, or has an empty text for it. At most 256 characters.
        /// </summary>
        public string? WhenArgumentMissing
        {
            get { return _WhenArgumentMissing; }
            set { _WhenArgumentMissing = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>read</c>: search the folder in <c>path</c> for records whose fields have these values, written as in <c>set</c>. Null reads one
        /// record. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Where
        {
            get { return _Where; }
            set { _Where = TestLimits.Map(value); }
        }

        /// <summary>
        /// Path of the record. <c>{name}</c> stands for an argument of the call, <c>{new}</c> for the id of a new record. Needed for all but <c>check</c>. At most 10,000 characters.
        /// </summary>
        public string? Path
        {
            get { return _Path; }
            set { _Path = TestLimits.Value(value); }
        }

        /// <summary>
        /// <c>read</c>: the fields to return, in order. Null for the whole file. At most 1,000 entries.
        /// </summary>
        public List<string>? Fields
        {
            get { return _Fields; }
            set { _Fields = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// <c>update</c> and <c>create</c>: field to its new value. A value is one <c>{name}</c>, which copies the argument, or JSON. Dots reach into nested objects. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Set
        {
            get { return _Set; }
            set { _Set = TestLimits.Map(value); }
        }

        /// <summary>
        /// <c>update</c> and <c>create</c>: field to a value that is added to the end of its list, written as in <c>set</c>. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Append
        {
            get { return _Append; }
            set { _Append = TestLimits.Map(value); }
        }

        /// <summary>
        /// <c>create</c>: id of the first new record. Null when the path comes from the arguments. At most 256 characters.
        /// </summary>
        public string? NewId
        {
            get { return _NewId; }
            set { _NewId = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>check</c>: the rules in order. The first one that is not met decides the answer. At most 1,000 entries.
        /// </summary>
        public List<TestToolRule>? Rules
        {
            get { return _Rules; }
            set { _Rules = TestLimits.Items(value); }
        }

        /// <summary>
        /// Answer when it worked, with <c>{name}</c> for arguments. Null returns the record, or a fixed sentence for <c>check</c>. At most 1,000,000 characters.
        /// </summary>
        public string? Success
        {
            get { return _Success; }
            set { _Success = TestLimits.Text(value); }
        }
    }
}
