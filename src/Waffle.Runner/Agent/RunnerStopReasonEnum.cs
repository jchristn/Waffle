namespace Waffle.Runner.Agent
{
    /// <summary>
    /// Why a run was stopped from outside.
    /// </summary>
    public enum RunnerStopReasonEnum
    {
        /// <summary>
        /// It was not.
        /// </summary>
        None,

        /// <summary>
        /// The server cancelled it.
        /// </summary>
        Cancelled,

        /// <summary>
        /// It reached the time limit of the owner.
        /// </summary>
        TimeLimit,

        /// <summary>
        /// The credential was revoked.
        /// </summary>
        CredentialRevoked,

        /// <summary>
        /// The lease is no longer valid; nothing of the run is kept.
        /// </summary>
        LeaseLost,

        /// <summary>
        /// The runner stops. The run continues at the next start.
        /// </summary>
        Shutdown
    }
}
