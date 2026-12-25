namespace Waffle.Judging
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Grades human-written labels with a judge and reports agreement and Cohen's kappa. Labels the judge cannot
    /// grade are counted as errors and left out of kappa. Thread safe (stateless).
    /// </summary>
    public static class JudgeCalibrator
    {
        /// <summary>
        /// Calibrate a judge.
        /// </summary>
        /// <param name="judge">Judge. Not null.</param>
        /// <param name="labels">Labels written by a person. Not null.</param>
        /// <param name="threshold">Kappa needed to count as calibrated (default 0.6). -1 to 1.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task<JudgeCalibrationResult> CalibrateAsync(IJudge judge, CalibrationLabelFile labels, double threshold, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(judge);
            ArgumentNullException.ThrowIfNull(labels);
            Guard.Range(threshold, -1, 1, nameof(threshold));
            JudgeCalibrationResult ret = new JudgeCalibrationResult { JudgeModel = judge.Info.Model };
            List<bool> human = new List<bool>();
            List<bool> model = new List<bool>();
            foreach (CalibrationLabel label in labels.Labels)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    JudgeVerdict v = await judge.EvaluateAsync(new JudgeRequest { Criterion = label.Criterion, Context = label.Context, Response = label.Response }, token).ConfigureAwait(false);
                    human.Add(label.HumanVerdict);
                    model.Add(v.Passed);
                    if (v.Passed == label.HumanVerdict) ret.Agreements++;
                    else ret.Disagreements.Add(label.Id);
                }
                catch (JudgeException)
                {
                    ret.Errors++;
                }
            }
            ret.Labels = human.Count;
            ret.Agreement = human.Count == 0 ? (double?)null : ret.Agreements / (double)human.Count;
            ret.Kappa = CohenKappa.Compute(human, model);
            ret.Calibrated = ret.Kappa != null && ret.Kappa.Value >= threshold;
            return ret;
        }
    }
}
