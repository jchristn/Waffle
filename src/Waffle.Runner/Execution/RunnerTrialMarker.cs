namespace Waffle.Runner.Execution
{
    /// <summary>
    /// Follows one trial through its asynchronous calls. The gate that made it guards it.
    /// </summary>
    internal sealed class RunnerTrialMarker
    {
        internal bool Entered { get; set; } = false;

        internal bool Left { get; set; } = false;
    }
}
