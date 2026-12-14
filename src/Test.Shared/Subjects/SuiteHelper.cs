namespace Test.Shared.Subjects
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;

    /// <summary>
    /// Shorthand for building Touchstone case descriptors.
    /// </summary>
    public static class SuiteHelper
    {
        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="suiteId">Suite id.</param>
        /// <param name="caseId">Case id.</param>
        /// <param name="displayName">Display name.</param>
        /// <param name="body">Body.</param>
        /// <returns>Descriptor.</returns>
        public static TestCaseDescriptor Case(string suiteId, string caseId, string displayName, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(suiteId, caseId, displayName, body, null, null);
        }
    }
}
