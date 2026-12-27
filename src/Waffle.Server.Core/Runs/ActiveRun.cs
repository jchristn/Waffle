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
        // Never asked for its wait handle, so it holds nothing that needs disposing, and a late caller cannot fail.
        private readonly SemaphoreSlim _Counters = new SemaphoreSlim(1, 1);
        private bool _PauseAsked = false;
        private bool _Ending = false;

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

        /// <summary>
        /// Store the counters of the run, unless its end is being stored.
        /// </summary>
        internal async Task SaveAsync(Func<Task> save, CancellationToken token)
        {
            Require.NotNull(save, nameof(save));
            await _Counters.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (!_Ending && Execution != null) await save().ConfigureAwait(false);
            }
            finally
            {
                _Counters.Release();
            }
        }

        /// <summary>
        /// Wait for counters that are being stored, and let no more follow: the end of the run has the last word.
        /// </summary>
        internal async Task EndAsync()
        {
            await _Counters.WaitAsync().ConfigureAwait(false);
            _Ending = true;
            _Counters.Release();
        }

        public void Dispose()
        {
            Cancel.Dispose();
        }
    }
}
