namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Cases to add to a test. Give one of <c>cases</c>, <c>from</c> and <c>count</c>.
    /// </summary>
    public class TestCaseRequest
    {
        private string? _TestHash = null;
        private List<TestCasePlacement>? _Cases = null;
        private List<string>? _From = null;
        private int? _Count = null;

        /// <summary>
        /// <c>testHash</c> of the test as you read it. Required. A test that changed since answers <c>conflict</c>. At most 256 characters.
        /// </summary>
        public string? TestHash
        {
            get { return _TestHash; }
            set { _TestHash = TestLimits.Name(value); }
        }

        /// <summary>
        /// Cases to add, at most 200. A free id is kept. One with <c>replaces</c> takes the place of that generated case.
        /// </summary>
        public List<TestCasePlacement>? Cases
        {
            get { return _Cases; }
            set { _Cases = TestLimits.Items(value, 200); }
        }

        /// <summary>
        /// Keys of generated cases to write out, at most 200. Each written case takes the place of its original, so it no longer depends on the seed.
        /// </summary>
        public List<string>? From
        {
            get { return _From; }
            set { _From = TestLimits.Texts(value, TestLimits.MaxName, 200); }
        }

        /// <summary>
        /// Write out this many generated cases, the first ones that are not written yet. 1 to 500.
        /// </summary>
        public int? Count
        {
            get { return _Count; }
            set { _Count = Require.Range(value, 1, 500); }
        }

        /// <summary>
        /// Seed of the generated cases in <c>from</c> and <c>count</c>. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }
    }
}
