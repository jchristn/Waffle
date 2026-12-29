namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// How many tests that ship with Waffle a tenant changed.
    /// </summary>
    public class TestChangesSummary
    {
        private int _ChangedTests = 0;
        private int _TestsOff = 0;

        /// <summary>
        /// Hash of all changes together, or null without any. Send it back to restore all originals.
        /// </summary>
        public string? ChangesHash { get; set; }

        /// <summary>
        /// Tests that differ from the original, those that are off included.
        /// </summary>
        public int ChangedTests
        {
            get { return _ChangedTests; }
            set { _ChangedTests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tests that are off.
        /// </summary>
        public int TestsOff
        {
            get { return _TestsOff; }
            set { _TestsOff = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether runs can use the changes.
        /// </summary>
        public bool Valid { get; set; }
    }
}
