namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A version of the tests that ship with Waffle and that finished runs used. Only runs of the same version are compared.
    /// </summary>
    public class TestSetInfo
    {
        private string _Tests = "";
        private int _Runs = 0;
        private List<ChangedTest> _ChangedTests = new List<ChangedTest>();

        /// <summary>
        /// Value for the filter <c>tests</c>: <c>original</c>, or the hash of the changes.
        /// </summary>
        public string Tests
        {
            get { return _Tests; }
            set { _Tests = value ?? ""; }
        }

        /// <summary>
        /// Finished runs with a score.
        /// </summary>
        public int Runs
        {
            get { return _Runs; }
            set { _Runs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// What was changed. Empty for the originals.
        /// </summary>
        public List<ChangedTest> ChangedTests
        {
            get { return _ChangedTests; }
            set { _ChangedTests = Require.NoNulls(value); }
        }

        /// <summary>
        /// Start of the newest run, or null without one.
        /// </summary>
        public DateTime? LastUtc { get; set; }
    }
}
