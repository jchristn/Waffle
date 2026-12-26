namespace Waffle.Judging
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Telemetry;

    /// <summary>
    /// Asks a judge for one vote and records it, whatever kind of judge it is.
    /// </summary>
    internal static class VoteRecorder
    {
        internal static async Task<JudgeVerdict> EvaluateAsync(IJudge judge, JudgeRequest request, string? checkId, PhaseMeter? meter, Func<JudgeAllowance>? allowances, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(judge);
            ArgumentNullException.ThrowIfNull(request);
            JudgeAllowance? allowance = allowances?.Invoke();
            if (allowance != null)
            {
                Action<AttemptMeasurement>? ended = request.AttemptEnded;
                request.Allowance = allowance;
                request.AttemptEnded = a =>
                {
                    ended?.Invoke(a);
                    allowance.Ended(a, judge.Pricing);
                };
            }
            JudgeVoteTelemetry record = CheckMapper.Vote(judge.Info, request, null);
            record.Vote = request.Vote + 1;
            using (TelemetryScope<JudgeVoteTelemetry> vote = TelemetryScope.Current.BeginVote(record, checkId, request.Policy?.Telemetry))
            {
                meter?.Enter();
                try
                {
                    JudgeVerdict verdict = await AskAsync(judge, request, allowance, token).ConfigureAwait(false);
                    CheckMapper.Decided(vote.Record, verdict, vote.Record.RawReply);
                    vote.End();
                    meter?.Done(TelemetryStatusEnum.Ok);
                    return verdict;
                }
                catch (Exception ex)
                {
                    CheckMapper.Undecided(vote.Record);
                    vote.Fail(ex);
                    meter?.Done(TelemetryScope.StatusOf(ex));
                    throw;
                }
                finally
                {
                    meter?.Leave();
                }
            }
        }

        private static async Task<JudgeVerdict> AskAsync(IJudge judge, JudgeRequest request, JudgeAllowance? allowance, CancellationToken token)
        {
            if (allowance == null) return await judge.EvaluateAsync(request, token).ConfigureAwait(false);
            allowance.Open();
            try
            {
                return await judge.EvaluateAsync(request, token).ConfigureAwait(false);
            }
            catch (JudgeException) when (allowance.Refusal != null)
            {
                // The judge wrapped the refusal. A limit is no failure of the judge.
                throw allowance.Refusal;
            }
            finally
            {
                allowance.Close();
            }
        }
    }
}
