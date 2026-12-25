namespace Waffle.Judging
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// A judge backed by its own subject (never the model under test): temperature 0, fixed rubric prompt
    /// (JudgePrompts), verdict read from the "VERDICT: PASS|FAIL" line. Transient subject errors and unparseable
    /// replies are retried up to JudgeOptions.MaxRetries times with a short backoff. Thread safe.
    /// </summary>
    public class SubjectJudge : IJudge, IDisposable
    {
        private int _RetryBaseDelayMs = 500;

        private readonly ISubject _Subject;
        private readonly JudgeOptions _Options;
        private long _Requests = 0;
        private bool _Disposed = false;

        /// <inheritdoc />
        public ReportJudge Info { get; } = new ReportJudge();

        /// <inheritdoc />
        public long Requests
        {
            get { return Interlocked.Read(ref _Requests); }
        }

        /// <summary>
        /// Delay before the first retry in milliseconds; doubles on each retry. Default 500, minimum 0.
        /// Minimum 0, maximum 60000.
        /// </summary>
        public int RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Instantiate the judge.
        /// </summary>
        /// <param name="subject">Judge subject. Not null. Disposed with the judge.</param>
        /// <param name="options">Options, or null for defaults.</param>
        /// <exception cref="ArgumentNullException">Subject is null.</exception>
        public SubjectJudge(ISubject subject, JudgeOptions? options)
        {
            ArgumentNullException.ThrowIfNull(subject);
            _Subject = subject;
            _Options = options ?? new JudgeOptions();
            Info.Model = subject.Info.Model;
            Info.Provider = subject.Info.Provider;
            Info.Endpoint = subject.Info.Endpoint;
            Info.Family = _Options.Family ?? ModelFamily.Detect(subject.Info.Model);
            Info.Kappa = _Options.Kappa;
            string? subjectFamily = _Options.SubjectFamily ?? ModelFamily.Detect(_Options.SubjectModel);
            if (Info.Family != null && subjectFamily != null && String.Equals(Info.Family, subjectFamily, StringComparison.OrdinalIgnoreCase))
                Info.Warnings.Add("The judge is from the same model family (" + Info.Family + ") as the subject; judged checks may favor the subject.");
            if (Info.Kappa == null) Info.Warnings.Add("The judge is uncalibrated; judged checks cannot reach Medium confidence.");
        }

        /// <inheritdoc />
        public async Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (_Disposed) throw new ObjectDisposedException(nameof(SubjectJudge));
            SamplingSettings sampling = new SamplingSettings { Temperature = _Subject.Capabilities.Sampling ? 0 : null, MaxTokens = _Options.MaxTokens };
            SubjectRequest sr = new SubjectRequest
            {
                System = JudgePrompts.System,
                Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = JudgePrompts.Build(request) } },
                Sampling = sampling
            };
            string lastProblem = "";
            int attempts = Math.Max(0, _Options.MaxRetries) + 1;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                token.ThrowIfCancellationRequested();
                if (attempt > 0 && RetryBaseDelayMs > 0) await Task.Delay(RetryBaseDelayMs * (1 << Math.Min(attempt - 1, 10)), token).ConfigureAwait(false);
                SubjectResponse response;
                try
                {
                    Interlocked.Increment(ref _Requests);
                    response = await _Subject.SendAsync(sr, token).ConfigureAwait(false);
                }
                catch (SubjectException ex) when (ex.IsTransient)
                {
                    lastProblem = ex.Message;
                    continue;
                }
                catch (SubjectException ex)
                {
                    throw new JudgeException("The judge request failed: " + ex.Message, ex);
                }
                string raw = response.Content ?? "";
                string? verdict = ResponseText.ExtractAnswer(raw, "VERDICT");
                string v = ResponseText.Normalize(verdict);
                if (v.StartsWith("pass", StringComparison.Ordinal) || v.StartsWith("fail", StringComparison.Ordinal))
                {
                    return new JudgeVerdict
                    {
                        Passed = v.StartsWith("pass", StringComparison.Ordinal),
                        Evidence = ResponseText.Evidence(ResponseText.ExtractAnswer(raw, "EVIDENCE") ?? ""),
                        Raw = raw.Length > 1000 ? raw.Substring(0, 1000) : raw
                    };
                }
                if (String.IsNullOrWhiteSpace(raw))
                {
                    // Reasoning models can spend the whole budget before writing any content: give the next attempt more room.
                    lastProblem = "empty reply (the judge may have used its whole budget of " + sampling.MaxTokens + " tokens on reasoning)";
                    sampling.MaxTokens = Math.Min((sampling.MaxTokens ?? _Options.MaxTokens) * 2, 32768);
                }
                else
                {
                    lastProblem = "unparseable verdict: " + ResponseText.Evidence(raw);
                }
            }
            throw new JudgeException("The judge gave no verdict after " + attempts + " attempt(s): " + lastProblem);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose the judge subject.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing) _Subject.Dispose();
            _Disposed = true;
        }
    }
}
