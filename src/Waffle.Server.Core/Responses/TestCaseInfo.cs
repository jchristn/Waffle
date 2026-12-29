namespace Waffle.Server.Core.Responses
{
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// A case of a test in a list.
    /// </summary>
    public class TestCaseInfo
    {
        private int? _Variant = null;
        private string _Key = "";
        private string _CaseId = "";
        private TestCaseOriginEnum _Origin = TestCaseOriginEnum.Generated;
        private string _Kind = "";
        private string _Message = "";
        private int _Checks = 0;
        private int _Conversations = 0;
        private int _Messages = 0;

        /// <summary>
        /// Key in its test: <c>v3</c> or the like for a generated case and for one that takes its place, <c>c-</c> and its id for one of your own.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// Case id, as in results: the test id, a slash and the key.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Name for people, or null.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Number of the generated case, or null for one of your own.
        /// </summary>
        public int? Variant
        {
            get { return _Variant; }
            set { _Variant = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Where it comes from.
        /// </summary>
        public TestCaseOriginEnum Origin
        {
            get { return _Origin; }
            set { _Origin = Require.Defined(value); }
        }

        /// <summary>
        /// Whether runs use it. A generated case that was removed stays in the list and is off.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// A code of <c>testKind</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Start of the last user message, at most 200 characters.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }

        /// <summary>
        /// Start of the correct answer to it, at most 200 characters.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// Checks that score it.
        /// </summary>
        public int Checks
        {
            get { return _Checks; }
            set { _Checks = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Conversations.
        /// </summary>
        public int Conversations
        {
            get { return _Conversations; }
            set { _Conversations = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// User messages in all of them.
        /// </summary>
        public int Messages
        {
            get { return _Messages; }
            set { _Messages = Require.AtLeastZero(value); }
        }
    }
}
