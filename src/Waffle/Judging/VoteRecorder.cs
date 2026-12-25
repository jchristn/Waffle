namespace Waffle.Judging
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Telemetry;

    /// <summary>
    /// Asks a judge for one vote and records it, whatever kind of judge it is.
    /// </summary>
    internal static class VoteRecorder
    {
        internal static async Task<JudgeVerdict> EvaluateAsync(IJudge judge, JudgeRequest request, string? checkId, PhaseMeter? meter, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(judge);
            ArgumentNullException.ThrowIfNull(request);
            JudgeVoteTelemetry record = CheckMapper.Vote(judge.Info, request, null);
            record.Vote = request.Vote + 1;
            using (TelemetryScope<JudgeVoteTelemetry> vote = TelemetryScope.Current.BeginVote(record, checkId, request.Policy?.Telemetry))
            {
                meter?.Enter();
                try
                {
                    JudgeVerdict verdict = await judge.EvaluateAsync(request, token).ConfigureAwait(false);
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
    }
}
