namespace Waffle.Server
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Parts of a server that the code hosting it may add or replace.
    /// </summary>
    public sealed class ServerOptions
    {
        private List<Func<ServerServices, IRunExecutor>> _Executors = new List<Func<ServerServices, IRunExecutor>>
        {
            services => new ServerRunExecutor(services.Subjects, services.Settings.Current.Runs, services.Logging),
            services => new RunnerRunExecutor(services.Database, services.RunnerHub, services.Subjects, services.Catalog)
        };
        private RunnerLinkSettings _RunnerLink = new RunnerLinkSettings();
        private TimeProvider _Clock = TimeProvider.System;
        private double _AuthenticationSeconds = 10;
        private double _HeartbeatSeconds = 15;
        private double _RecheckSeconds = 30;

        /// <summary>
        /// Creates the parts that run evaluations, in the order they are preferred. Each gets the services of its server.
        /// Default: the executor inside the server.
        /// </summary>
        public List<Func<ServerServices, IRunExecutor>> Executors
        {
            get { return _Executors; }
            set { _Executors = Require.NotNull(value, nameof(Executors)); }
        }

        /// <summary>
        /// Times of the runner link. Defaults of the runner protocol, never null.
        /// </summary>
        public RunnerLinkSettings RunnerLink
        {
            get { return _RunnerLink; }
            set { _RunnerLink = Require.NotNull(value, nameof(RunnerLink)); }
        }

        /// <summary>
        /// Clock for the days of the log files and for the waits between clean-ups and counts. Default the clock of the system.
        /// </summary>
        public TimeProvider Clock
        {
            get { return _Clock; }
            set { _Clock = Require.NotNull(value, nameof(Clock)); }
        }

        /// <summary>
        /// Resolves host names of model endpoints, or null for the resolver of the system. Default null.
        /// </summary>
        public Func<string, CancellationToken, Task<IPAddress[]>>? Resolve { get; set; }

        /// <summary>
        /// Folder with the packs that ship with Waffle. Null takes <c>packs</c> beside the program.
        /// </summary>
        public string? PacksFolder { get; set; }

        /// <summary>
        /// Seconds an event client has to sign in. Minimum 0.1. Maximum 300. Default 10.
        /// </summary>
        public double AuthenticationSeconds
        {
            get { return _AuthenticationSeconds; }
            set { _AuthenticationSeconds = Require.Range(value, 0.1, 300.0, nameof(AuthenticationSeconds))!.Value; }
        }

        /// <summary>
        /// Seconds between two heartbeats to an event client. Minimum 0.1. Maximum 300. Default 15.
        /// </summary>
        public double HeartbeatSeconds
        {
            get { return _HeartbeatSeconds; }
            set { _HeartbeatSeconds = Require.Range(value, 0.1, 300.0, nameof(HeartbeatSeconds))!.Value; }
        }

        /// <summary>
        /// Seconds between two checks of an event client's session. Minimum 0.1. Maximum 300. Default 30.
        /// </summary>
        public double RecheckSeconds
        {
            get { return _RecheckSeconds; }
            set { _RecheckSeconds = Require.Range(value, 0.1, 300.0, nameof(RecheckSeconds))!.Value; }
        }
    }
}
