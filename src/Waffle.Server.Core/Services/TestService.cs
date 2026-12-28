namespace Waffle.Server.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Written tests: reading, changing, trying and copying them.
    /// </summary>
    public sealed class TestService
    {
        private readonly CatalogService _Catalog;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="catalog">Suites.</param>
        public TestService(CatalogService catalog)
        {
            _Catalog = Require.NotNull(catalog, nameof(catalog));
        }

        /// <summary>Read a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public Task<TestDetail> ReadAsync(Caller caller, string suiteId, string testId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            throw new NotImplementedException();
        }

        /// <summary>Add a test to a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="request">Name and definition.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public Task<TestDetail> CreateAsync(Caller caller, string suiteId, TestRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(request, nameof(request));
            throw new NotImplementedException();
        }

        /// <summary>Change a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="request">Definition and the hash of the suite it is based on.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public Task<TestDetail> UpdateAsync(Caller caller, string suiteId, string testId, TestRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(request, nameof(request));
            throw new NotImplementedException();
        }

        /// <summary>Delete a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="suiteHash">Hash of the suite as the caller read it. Null is refused.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task DeleteAsync(Caller caller, string suiteId, string testId, string? suiteHash, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            throw new NotImplementedException();
        }

        /// <summary>Try a test without storing it.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Definition, and a reply to grade.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was found.</returns>
        public Task<TestCheckResponse> CheckAsync(Caller caller, TestCheckRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            throw new NotImplementedException();
        }

        /// <summary>Turn a case of a template into a written test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="templateId">Template.</param>
        /// <param name="request">Which case.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Definition, or why there is none.</returns>
        public Task<TestCopyResponse> CopyAsync(Caller caller, string templateId, TestCopyRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(templateId, nameof(templateId));
            Require.NotNull(request, nameof(request));
            throw new NotImplementedException();
        }
    }
}
