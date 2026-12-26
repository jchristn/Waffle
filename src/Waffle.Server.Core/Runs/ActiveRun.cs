namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A run that this server executes now.
    /// </summary>
    internal sealed class ActiveRun : IDisposable
    {
        private readonly object _Lock = new object();
        private RunExecution? _Execution = null;
        private Task _Task = Task.CompletedTask;
        private bool _PauseAsked = false;

        internal string TenantId { get; }

        internal CancellationTokenSource Cancel { get; }

        internal Task Task
        {
            get { return _Task; }
            set { _Task = Require.NotNull(value, nameof(Task)); }
        }

        internal RunExecution? Execution
        {
            get { lock (_Lock) return _Execution; }
        }

        internal ActiveRun(string tenantId, CancellationToken stopping)
        {
            TenantId = Require.NotBlank(tenantId, nameof(tenantId));
            Cancel = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        }

        internal void Attach(RunExecution execution)
        {
            Require.NotNull(execution, nameof(execution));
            lock (_Lock)
            {
                _Execution = execution;
                if (_PauseAsked) execution.RequestPause();
            }
        }

        internal void Pause()
        {
            lock (_Lock)
            {
                _PauseAsked = true;
                _Execution?.RequestPause();
            }
        }

        public void Dispose()
        {
            Cancel.Dispose();
        }
    }
}
