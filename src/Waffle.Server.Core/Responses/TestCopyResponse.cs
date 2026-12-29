namespace Waffle.Server.Core.Responses
{
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A case as a written test. Nothing is stored: send the definition in a <c>TestRequest</c>.
    /// </summary>
    public class TestCopyResponse
    {
        private string _TemplateId = "";
        private string _CaseId = "";
        private int _Variant = 0;
        private int? _FittingCases = null;
        private int _CaseCount = 0;

        /// <summary>
        /// Template id.
        /// </summary>
        public string TemplateId
        {
            get { return _TemplateId; }
            set { _TemplateId = value ?? ""; }
        }

        /// <summary>
        /// Case that was copied.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Seed used. Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Variant used.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the case can be a written test.
        /// </summary>
        public bool Copyable { get; set; } = false;

        /// <summary>
        /// A code of <c>testCopyBlock</c>. Null when it can be copied.
        /// </summary>
        public string? CopyBlock { get; set; }

        /// <summary>
        /// The test without an <c>id</c>. Null when it cannot be copied.
        /// </summary>
        public TestDefinition? Definition { get; set; }

        /// <summary>
        /// With <c>copyBlock</c> <c>tooLarge</c>: how many of the cases fit into one test. Ask for that <c>count</c> to copy them. Otherwise null.
        /// </summary>
        public int? FittingCases
        {
            get { return _FittingCases; }
            set { _FittingCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases in the definition.
        /// </summary>
        public int CaseCount
        {
            get { return _CaseCount; }
            set { _CaseCount = Require.AtLeastZero(value); }
        }
    }
}
