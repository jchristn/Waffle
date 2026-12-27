namespace Waffle.Server.Core.Results
{
    using System.Globalization;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// Record ids that follow from a run and its cases. Telemetry can refer to a trial before its result is stored, and
    /// storing a result twice gives the same rows.
    /// </summary>
    public static class ResultIds
    {
        /// <summary>
        /// Id of a case.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="caseKey">Case id inside the run.</param>
        /// <returns>Id.</returns>
        public static string Case(string runId, string caseKey)
        {
            return "cas_" + Short(Require.NotBlank(runId, nameof(runId)) + "|" + Require.NotBlank(caseKey, nameof(caseKey)));
        }

        /// <summary>
        /// Id of a trial.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="caseKey">Case id inside the run.</param>
        /// <param name="trialNumber">Trial number, 0 or more.</param>
        /// <returns>Id.</returns>
        public static string Trial(string runId, string caseKey, int trialNumber)
        {
            Require.Range(trialNumber, 0, System.Int32.MaxValue, nameof(trialNumber));
            return "trl_" + Short(Require.NotBlank(runId, nameof(runId)) + "|" + Require.NotBlank(caseKey, nameof(caseKey)) + "|" + trialNumber.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Id of a check.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <param name="checkKey">Check id inside the case.</param>
        /// <param name="position">Position of the check in the trial, 0 or more.</param>
        /// <returns>Id.</returns>
        public static string Check(string trialId, string checkKey, int position)
        {
            Require.Range(position, 0, System.Int32.MaxValue, nameof(position));
            return "chk_" + Short(Require.NotBlank(trialId, nameof(trialId)) + "|" + Require.NotNull(checkKey, nameof(checkKey)) + "|" + position.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Id of a judge vote that a report holds.
        /// </summary>
        /// <param name="checkId">Check.</param>
        /// <param name="number">Number of the vote. Minimum 1.</param>
        /// <returns>Id.</returns>
        public static string Vote(string checkId, int number)
        {
            Require.Range(number, 1, System.Int32.MaxValue, nameof(number));
            return "jvt_" + Short(Require.NotBlank(checkId, nameof(checkId)) + "|" + number.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Id of the scores so far of a dimension.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="dimension">Dimension.</param>
        /// <returns>Id.</returns>
        internal static string Dimension(string runId, string dimension)
        {
            return Ids.RunDimension + Short(Require.NotBlank(runId, nameof(runId)) + "|" + Require.NotNull(dimension, nameof(dimension)));
        }

        /// <summary>
        /// Id of the scores so far of a sub-dimension.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="dimension">Dimension.</param>
        /// <param name="subDimension">Sub-dimension.</param>
        /// <returns>Id.</returns>
        internal static string SubDimension(string runId, string dimension, string subDimension)
        {
            return Ids.RunSubDimension + Short(Require.NotBlank(runId, nameof(runId)) + "|" + Require.NotNull(dimension, nameof(dimension)) + "|" + Require.NotNull(subDimension, nameof(subDimension)));
        }

        private static string Short(string text)
        {
            return Tokens.Hash(text).Substring(0, 24);
        }
    }
}
