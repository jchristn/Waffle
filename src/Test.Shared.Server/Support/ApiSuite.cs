namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Server;

    /// <summary>
    /// Builds a suite whose cases share one running server.
    /// </summary>
    public sealed class ApiSuite
    {
        private readonly string _Id;
        private readonly string _Name;
        private readonly TestDatabaseEnum _Kind;
        private readonly string? _Skip;
        private readonly List<TestCaseDescriptor> _Cases = new List<TestCaseDescriptor>();
        private ServerHost? _Host = null;

        /// <summary>
        /// Settings by environment variable.
        /// </summary>
        public Dictionary<string, string> Settings { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Creates the server options when the suite starts.
        /// </summary>
        public Func<ServerOptions> Options { get; init; } = () => new ServerOptions();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="id">Suite id. The database is added to it.</param>
        /// <param name="name">Name.</param>
        /// <param name="kind">Database.</param>
        public ApiSuite(string id, string name, TestDatabaseEnum kind)
        {
            _Id = id + kind;
            _Name = name + " on " + kind;
            _Kind = kind;
            _Skip = ServerSuites.Skip(kind);
        }

        /// <summary>
        /// Add a case.
        /// </summary>
        /// <param name="id">Case id.</param>
        /// <param name="name">What it proves.</param>
        /// <param name="run">Test.</param>
        public void Add(string id, string name, Func<ServerHost, CancellationToken, Task> run)
        {
            _Cases.Add(ServerSuites.Case(_Id, id, name, ct => run(_Host ?? throw new InvalidOperationException("The server did not start."), ct), _Skip));
        }

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public TestSuiteDescriptor Build()
        {
            return new TestSuiteDescriptor(_Id, _Name, _Cases, async ct =>
            {
                if (_Skip == null) _Host = await ServerHost.StartAsync(_Kind, Settings, Options(), ct).ConfigureAwait(false);
            }, async ct =>
            {
                if (_Host != null) await _Host.DisposeAsync().ConfigureAwait(false);
            });
        }
    }
}
