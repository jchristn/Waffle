namespace Waffle.Server.Core.Models
{
    /// <summary>
    /// What continuing a run that stopped would do.
    /// </summary>
    public class RunResume
    {
        /// <summary>
        /// Whether the run can be continued. Default true.
        /// </summary>
        public bool Possible { get; set; } = true;

        /// <summary>
        /// Whether the finished trials are gone, so that the run would begin again. What it used so far stays counted. Default false.
        /// </summary>
        public bool StartsOver { get; set; } = false;

        /// <summary>
        /// Why it is not possible, why it starts over or what it waits for, or null when it simply goes on.
        /// </summary>
        public RunMessage? Reason { get; set; } = null;
    }
}
