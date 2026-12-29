namespace Waffle.Server.Core
{
    using PrettyId;

    /// <summary>
    /// Record ids: a prefix for the kind of record and a part that sorts by creation time. Thread safe.
    /// </summary>
    public static class Ids
    {
        private const int _Length = 28;
        private static readonly IdGenerator _Generator = new IdGenerator();

        internal const string Tenant = "ten_";
        internal const string User = "usr_";
        internal const string Credential = "crd_";
        internal const string Session = "ses_";
        internal const string AuditEvent = "aud_";
        internal const string Secret = "sec_";
        internal const string Subject = "sub_";
        internal const string Judge = "jdg_";
        internal const string Profile = "prf_";
        internal const string Suite = "sui_";
        internal const string SuiteFile = "sfl_";
        internal const string TestChange = "tch_";
        internal const string TestSet = "tst_";
        internal const string Pack = "pck_";
        internal const string PackFile = "pfl_";
        internal const string Runner = "rnr_";
        internal const string RunnerEvent = "rne_";
        internal const string RunnerEnrollment = "ren_";
        internal const string Run = "run_";
        internal const string RunSetting = "rst_";
        internal const string RunPhase = "rph_";
        internal const string RunEvent = "evt_";
        internal const string RunJournalEntry = "jnl_";
        internal const string RunLabel = "rlb_";
        internal const string RunDimension = "rdm_";
        internal const string RunSubDimension = "rsd_";
        internal const string RunCase = "cas_";
        internal const string Trial = "trl_";
        internal const string Check = "chk_";
        internal const string JudgeVote = "jvt_";
        internal const string TaskResult = "tsk_";
        internal const string PerformanceSample = "psm_";
        internal const string PerformanceSummary = "psu_";
        internal const string TrialSession = "tss_";
        internal const string Turn = "trn_";
        internal const string ModelRequest = "mrq_";
        internal const string RequestAttempt = "att_";
        internal const string ToolCallRecord = "tcl_";
        internal const string WorkspaceCommand = "wcm_";
        internal const string FileChange = "fch_";
        internal const string HarnessEvent = "hev_";
        internal const string Payload = "pay_";
        internal const string PayloadReference = "pre_";
        internal const string Baseline = "bas_";
        internal const string Comparison = "cmp_";
        internal const string Job = "job_";
        internal const string RequestHistoryEntry = "rqh_";

        /// <summary>
        /// A new id.
        /// </summary>
        /// <param name="prefix">Prefix with its underscore.</param>
        /// <returns>Id of 28 characters.</returns>
        public static string New(string prefix)
        {
            Require.NotBlank(prefix, nameof(prefix));
            return _Generator.GenerateKSortable(prefix, _Length);
        }
    }
}
