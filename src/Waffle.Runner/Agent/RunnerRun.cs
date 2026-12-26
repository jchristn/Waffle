namespace Waffle.Runner.Agent
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Performance;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Runner.Spool;

    /// <summary>
    /// One lease held by the runner: its files, state and what was sent. Thread safe.
    /// </summary>
    internal sealed class RunnerRun : IDisposable
    {
        private const int _MaxSentMessages = 32;
        private const long _MaxSentChars = 8 * 1024 * 1024;
        private readonly object _Lock = new object();
        private RunnerRunStateEnum _State = RunnerRunStateEnum.Accepted;
        private RunnerStopReasonEnum _Stop = RunnerStopReasonEnum.None;
        private CancellationTokenSource? _Cancel = null;
        private volatile Task _Work = Task.CompletedTask;
        private bool _Ending = false;
        private long _Sent = 0;
        private long _SentChars = 0;
        private long _ProgressAt = Stopwatch.GetTimestamp();
        private EvaluationProgress _Progress = new EvaluationProgress();
        private PerformanceProgress _Measured = new PerformanceProgress();
        private RunnerPackCount _Packs = new RunnerPackCount(0, 0, 0);

        internal string Folder { get; }

        internal RunnerRunFile File { get; }

        internal RunnerSpool Spool { get; }

        internal RunnerPauseGate Gate { get; } = new RunnerPauseGate();

        internal Task Work
        {
            get { return _Work; }
            set { _Work = RunnerGuard.NotNull(value); }
        }

        internal string RunId
        {
            get { return File.Offer.RunId; }
        }

        internal long LeaseEpoch
        {
            get { return File.Offer.LeaseEpoch; }
        }

        internal bool Finished
        {
            get { return Spool.Ended; }
        }

        internal RunnerRunStateEnum State
        {
            get { lock (_Lock) return _State; }
        }

        internal RunnerStopReasonEnum StopReason
        {
            get { lock (_Lock) return _Stop; }
        }

        internal RunnerRun(string folder, RunnerRunFile file, RunnerSpool spool)
        {
            Folder = RunnerGuard.Text(folder, 4096, nameof(folder));
            File = RunnerGuard.NotNull(file, nameof(file));
            Spool = RunnerGuard.NotNull(spool, nameof(spool));
            _Sent = spool.AcknowledgedSequence;
            _Ending = spool.Ended;
        }

        internal static string FilePath(string folder)
        {
            return Path.Combine(folder, "run.json");
        }

        internal void Save()
        {
            lock (_Lock) RunnerFiles.WriteAtomic(FilePath(Folder), JsonSerializer.Serialize(File, RunnerStorageJsonContext.Default.RunnerRunFile), true);
        }

        internal void SetState(RunnerRunStateEnum state, bool continues, string? message)
        {
            lock (_Lock)
            {
                if (_Ending) return;
                _State = state;
                Spool.Append(new RunnerRunStateMessage { State = state, AtUtc = DateTime.UtcNow, Attempt = Math.Max(1, File.Attempt), Continues = continues, Message = message });
            }
        }

        internal void StartOver(bool everything, string reason)
        {
            lock (_Lock)
            {
                if (_State == RunnerRunStateEnum.Cancelling) return;
                RunnerRunStateEnum before = _State;
                SetState(RunnerRunStateEnum.Running, !everything, RunnerGuard.NotNull(reason, nameof(reason)));
                if (before == RunnerRunStateEnum.Pausing || before == RunnerRunStateEnum.Paused) SetState(before, false, null);
            }
        }

        internal void Pause(bool pause)
        {
            lock (_Lock)
            {
                if (_Ending || _Stop != RunnerStopReasonEnum.None || File.Paused == pause) return;
                File.Paused = pause;
                Save();
                ApplyPause();
            }
        }

        internal void ApplyPause()
        {
            lock (_Lock)
            {
                if (_State == RunnerRunStateEnum.Accepted || _State == RunnerRunStateEnum.WaitingForSecret || _State == RunnerRunStateEnum.Cancelling) return;
                if (File.Paused)
                {
                    if (Gate.Paused) return;
                    SetState(RunnerRunStateEnum.Pausing, false, null);
                    Gate.Pause(Idle);
                }
                else if (Gate.Paused)
                {
                    Gate.Resume();
                    SetState(RunnerRunStateEnum.Running, true, null);
                }
            }
        }

        internal bool Start(CancellationTokenSource cancel)
        {
            lock (_Lock)
            {
                if (_Stop != RunnerStopReasonEnum.None || _Ending) return false;
                _Cancel = cancel;
                return true;
            }
        }

        internal bool TryStop(RunnerStopReasonEnum reason)
        {
            CancellationTokenSource? cancel;
            lock (_Lock)
            {
                // The first reason stands, but a lost lease overrides all, because nothing of the run is kept.
                if (_Ending && reason != RunnerStopReasonEnum.LeaseLost) return false;
                if (_Stop != RunnerStopReasonEnum.None && reason != RunnerStopReasonEnum.LeaseLost && _Stop != RunnerStopReasonEnum.Shutdown) return false;
                _Stop = reason;
                if (reason == RunnerStopReasonEnum.Cancelled || reason == RunnerStopReasonEnum.CredentialRevoked)
                {
                    // The run must stop even when the disk is full.
                    try { SetState(RunnerRunStateEnum.Cancelling, false, null); }
                    catch (IOException) { }
                }
                cancel = _Cancel;
            }
            try { cancel?.Cancel(); }
            catch (ObjectDisposedException) { }
            return true;
        }

        internal RunnerStopReasonEnum BeginEnd()
        {
            lock (_Lock)
            {
                if (_Stop != RunnerStopReasonEnum.Shutdown && _Stop != RunnerStopReasonEnum.LeaseLost) _Ending = true;
                _Cancel = null;
                return _Stop;
            }
        }

        internal void SetMeasured(PerformanceProgress progress)
        {
            RunnerGuard.NotNull(progress, nameof(progress));
            lock (_Lock) _Measured = progress;
        }

        internal void SetPacks(RunnerPackCount count)
        {
            RunnerGuard.NotNull(count, nameof(count));
            lock (_Lock) _Packs = count;
        }

        internal void SetProgress(EvaluationProgress progress)
        {
            lock (_Lock) _Progress = progress;
        }

        internal void ResetSent()
        {
            lock (_Lock)
            {
                _Sent = Spool.AcknowledgedSequence;
                _SentChars = 0;
                _ProgressAt = Stopwatch.GetTimestamp();
            }
        }

        internal bool Acknowledge(long sequence)
        {
            lock (_Lock)
            {
                if (!Spool.Acknowledge(sequence)) return false;
                _ProgressAt = Stopwatch.GetTimestamp();
                if (_Sent <= Spool.AcknowledgedSequence)
                {
                    _Sent = Spool.AcknowledgedSequence;
                    _SentChars = 0;
                }
                return true;
            }
        }

        internal string? NextToSend()
        {
            lock (_Lock)
            {
                if (_Stop == RunnerStopReasonEnum.LeaseLost) return null;
                if (_Sent - Spool.AcknowledgedSequence >= _MaxSentMessages || _SentChars >= _MaxSentChars) return null;
                string? text = Spool.ReadAfter(_Sent);
                if (text == null) return null;
                if (_Sent == Spool.AcknowledgedSequence) _ProgressAt = Stopwatch.GetTimestamp();
                _Sent++;
                _SentChars += text.Length;
                return text;
            }
        }

        internal bool ResendIfStuck(TimeSpan limit)
        {
            lock (_Lock)
            {
                if (_Sent <= Spool.AcknowledgedSequence || Stopwatch.GetElapsedTime(_ProgressAt) < limit) return false;
                ResetSent();
                return true;
            }
        }

        internal RunnerActiveRun Describe()
        {
            lock (_Lock)
            {
                return new RunnerActiveRun
                {
                    RunId = RunId,
                    LeaseEpoch = LeaseEpoch,
                    State = _State,
                    Finished = Finished,
                    Attempt = Math.Max(1, File.Attempt),
                    LastSequence = Spool.LastSequence,
                    AcknowledgedSequence = Spool.AcknowledgedSequence,
                    TotalTrials = _Progress.TotalTrials,
                    CompletedTrials = _Progress.CompletedTrials,
                    ActiveTrials = _Progress.ActiveTrials,
                    Errors = _Progress.Errors,
                    Requests = _Progress.Requests,
                    Retries = _Progress.Retries,
                    JudgeRequests = _Progress.JudgeRequests,
                    JudgeInputTokens = _Progress.JudgeInputTokens,
                    JudgeOutputTokens = _Progress.JudgeOutputTokens,
                    JudgeCostUsd = _Progress.JudgeCostUsd,
                    ChecksTotal = _Progress.ChecksTotal,
                    ChecksPassed = _Progress.ChecksPassed,
                    EstimatedCostUsd = _Progress.EstimatedCostUsd,
                    InputTokens = _Progress.InputTokens,
                    OutputTokens = _Progress.OutputTokens,
                    Measurements = _Measured.Completed,
                    TotalMeasurements = _Measured.Planned,
                    PackTrials = _Packs.Planned,
                    CompletedPackTrials = _Packs.Completed,
                    PassedPackTrials = _Packs.Passed
                };
            }
        }

        public void Dispose()
        {
            Spool.Dispose();
        }

        private void Idle()
        {
            lock (_Lock)
            {
                if (File.Paused && _State == RunnerRunStateEnum.Pausing) SetState(RunnerRunStateEnum.Paused, false, null);
            }
        }
    }
}
