namespace Waffle.Server.Core.Services
{
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A change of a test that ships with Waffle, before and after an edit.
    /// </summary>
    internal sealed class TestChangeEdit
    {
        /// <summary>
        /// Test.
        /// </summary>
        internal string TestId { get; }

        /// <summary>
        /// Hash of the change as it was read, or null when there was none.
        /// </summary>
        internal string? OldHash { get; }

        /// <summary>
        /// The change with its text, or null to restore the original.
        /// </summary>
        internal StoredTestChange? Changed { get; }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="testId">Test.</param>
        /// <param name="oldHash">Hash of the change as it was read, or null.</param>
        /// <param name="changed">New change, or null.</param>
        internal TestChangeEdit(string testId, string? oldHash, StoredTestChange? changed)
        {
            TestId = Require.NotBlank(testId, nameof(testId));
            OldHash = oldHash;
            Changed = changed;
        }
    }
}
