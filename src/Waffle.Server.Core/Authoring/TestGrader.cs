namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// One way to score the answer, with its checks.
    /// </summary>
    public class TestGrader
    {
        private string _Type = "";
        private string? _SchemaJson = null;
        private List<TestCheck> _Checks = new List<TestCheck>();

        /// <summary>
        /// A code of <c>testCheckType</c>. At most 256 characters.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// JSON schema the answer must satisfy, as text. Only for <c>jsonSchema</c>. At most 1,000,000 characters.
        /// </summary>
        public string? SchemaJson
        {
            get { return _SchemaJson; }
            set { _SchemaJson = TestLimits.Text(value); }
        }

        /// <summary>
        /// Whether the JSON may stand in a code block. Only for <c>jsonSchema</c>.
        /// </summary>
        public bool AllowFence { get; set; } = false;

        /// <summary>
        /// Checks. At most 1,000 entries.
        /// </summary>
        public List<TestCheck> Checks
        {
            get { return _Checks; }
            set { _Checks = TestLimits.Items(value) ?? new List<TestCheck>(); }
        }
    }
}
