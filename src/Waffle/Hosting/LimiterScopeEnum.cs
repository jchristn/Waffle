namespace Waffle.Hosting
{
    /// <summary>
    /// How much work one lease of a limiter covers.
    /// </summary>
    public enum LimiterScopeEnum
    {
        /// <summary>
        /// One lease for each request, given back before a retry waits. Runs that share the limiter take turns.
        /// </summary>
        Request,

        /// <summary>
        /// One lease for the whole run, from before its first request until its last trial is graded. No other work of the
        /// limiter gets in between, and nothing inside the run asks the limiter again, so a limit of 1 cannot block it.
        /// </summary>
        Run
    }
}
