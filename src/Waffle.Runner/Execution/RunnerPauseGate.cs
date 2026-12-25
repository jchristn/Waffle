namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Pauses a run between trials: a trial that has sent its first request finishes, and a new one waits. Call BeginTrial
    /// and EndTrial in the asynchronous flow of the trial, and EnterAsync before each request. Thread safe.
    /// </summary>
    public class RunnerPauseGate
    {
        private readonly object _Lock = new object();
        private readonly AsyncLocal<RunnerTrialMarker?> _Trial = new AsyncLocal<RunnerTrialMarker?>();
        private TaskCompletionSource? _Resumed = null;
        private int _Active = 0;
        private Action? _Idle = null;

        /// <summary>
        /// Whether new trials wait.
        /// </summary>
        public bool Paused
        {
            get { lock (_Lock) return _Resumed != null; }
        }

        /// <summary>
        /// Trials that have sent a request and have not ended.
        /// </summary>
        public int Active
        {
            get { lock (_Lock) return _Active; }
        }

        /// <summary>
        /// Stop new trials. Has no effect while paused.
        /// </summary>
        /// <param name="idle">Called once when no trial is active, possibly before this method returns; not called after Resume. Not null.</param>
        /// <exception cref="ArgumentNullException">Idle is null.</exception>
        public void Pause(Action idle)
        {
            ArgumentNullException.ThrowIfNull(idle);
            bool now;
            lock (_Lock)
            {
                if (_Resumed != null) return;
                _Resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                now = _Active < 1;
                _Idle = now ? null : idle;
            }
            if (now) idle();
        }

        /// <summary>
        /// Let waiting trials continue. Has no effect unless paused.
        /// </summary>
        public void Resume()
        {
            TaskCompletionSource? resumed;
            lock (_Lock)
            {
                resumed = _Resumed;
                _Resumed = null;
                _Idle = null;
            }
            resumed?.TrySetResult();
        }

        /// <summary>
        /// Mark the start of a trial in the current asynchronous flow.
        /// </summary>
        public void BeginTrial()
        {
            _Trial.Value = new RunnerTrialMarker();
        }

        /// <summary>
        /// Mark the end of the trial of the current asynchronous flow. Has no effect when there is none.
        /// </summary>
        public void EndTrial()
        {
            RunnerTrialMarker? trial = _Trial.Value;
            if (trial != null) Leave(trial);
        }

        internal void Leave(RunnerTrialMarker trial)
        {
            ArgumentNullException.ThrowIfNull(trial);
            Action? idle = null;
            lock (_Lock)
            {
                if (trial.Left) return;
                trial.Left = true;
                if (!trial.Entered) return;
                _Active--;
                if (_Active < 1 && _Resumed != null)
                {
                    idle = _Idle;
                    _Idle = null;
                }
            }
            idle?.Invoke();
        }

        /// <summary>
        /// Wait until the trial of the current flow may send. Returns at once for a trial that sent before and for calls
        /// outside a trial.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
        public async Task EnterAsync(CancellationToken token)
        {
            RunnerTrialMarker? trial = _Trial.Value;
            if (trial != null) await EnterAsync(trial, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Wait until a new trial may start, for work that has no asynchronous flow of its own to mark.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The trial. Dispose it when the trial ends.</returns>
        /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
        public async Task<IDisposable> EnterTrialAsync(CancellationToken token)
        {
            RunnerTrialMarker trial = new RunnerTrialMarker();
            await EnterAsync(trial, token).ConfigureAwait(false);
            return new RunnerTrialPlace(this, trial);
        }

        private async Task EnterAsync(RunnerTrialMarker trial, CancellationToken token)
        {
            while (true)
            {
                Task resumed;
                lock (_Lock)
                {
                    if (trial.Entered) return;
                    if (_Resumed == null)
                    {
                        trial.Entered = true;
                        _Active++;
                        return;
                    }
                    resumed = _Resumed.Task;
                }
                await resumed.WaitAsync(token).ConfigureAwait(false);
            }
        }
    }
}
