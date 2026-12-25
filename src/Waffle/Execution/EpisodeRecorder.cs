namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Runs an episode inside a harness record. The subject can add what only it knows to TelemetryScope.Current.
    /// </summary>
    internal static class EpisodeRecorder
    {
        internal static async Task<EpisodeResult> RunAsync(IEpisodeSubject subject, EpisodeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(request);
            using (TelemetryScope<HarnessTelemetry> harness = TelemetryScope.Current.Begin(RequestMapper.Harness(subject.Info, request)))
            {
                try
                {
                    EpisodeResult ret = await subject.RunEpisodeAsync(request, token).ConfigureAwait(false);
                    RequestMapper.Succeeded(harness.Record, ret);
                    harness.End();
                    return ret;
                }
                catch (Exception ex)
                {
                    RequestMapper.Failed(harness.Record, ex);
                    harness.Fail(ex);
                    throw;
                }
            }
        }
    }
}
