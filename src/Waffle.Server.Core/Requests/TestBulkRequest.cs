namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Action on several tests. It is done for all of them or for none.
    /// </summary>
    public class TestBulkRequest
    {
        private List<TestReference>? _Tests = null;
        private TestActionEnum? _Action = null;
        private string? _TargetSuiteId = null;
        private TestCopyCasesEnum? _Cases = null;
        private int? _Count = null;

        /// <summary>
        /// The tests, at most 200, each once. Required.
        /// </summary>
        public List<TestReference>? Tests
        {
            get { return _Tests; }
            set { _Tests = TestLimits.Items(value, 200); }
        }

        /// <summary>
        /// What to do. Required. <c>delete</c> and <c>move</c> are for own tests, <c>restore</c> for those that ship with Waffle, the others for both.
        /// </summary>
        public TestActionEnum? Action
        {
            get { return _Action; }
            set { _Action = Require.Defined(value); }
        }

        /// <summary>
        /// Own suite for <c>copy</c> and <c>move</c>. Required for them. At most 512 characters.
        /// </summary>
        public string? TargetSuiteId
        {
            get { return _TargetSuiteId; }
            set { _TargetSuiteId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// <c>copy</c>: how many cases a copy of a generated test gets. Default <c>all</c>.
        /// </summary>
        public TestCopyCasesEnum? Cases
        {
            get { return _Cases; }
            set { _Cases = Require.Defined(value); }
        }

        /// <summary>
        /// <c>copy</c> with <c>cases</c> <c>count</c>: the number. 1 to 500.
        /// </summary>
        public int? Count
        {
            get { return _Count; }
            set { _Count = Require.Range(value, 1, 500); }
        }

        /// <summary>
        /// <c>copy</c>: seed of the cases. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }
    }
}
