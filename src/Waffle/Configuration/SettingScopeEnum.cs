namespace Waffle.Configuration
{
    /// <summary>
    /// Where a setting can be given, from widest to narrowest within a step.
    /// </summary>
    public enum SettingScopeEnum
    {
        /// <summary>
        /// Built-in default.
        /// </summary>
        Default,

        /// <summary>
        /// The whole run: the profile's defaults, or a value given on the request or command line.
        /// </summary>
        Run,

        /// <summary>
        /// One step.
        /// </summary>
        Step,

        /// <summary>
        /// One dimension.
        /// </summary>
        Dimension,

        /// <summary>
        /// One sub-dimension.
        /// </summary>
        SubDimension,

        /// <summary>
        /// One case template.
        /// </summary>
        Template,

        /// <summary>
        /// One performance probe.
        /// </summary>
        Probe,

        /// <summary>
        /// One task pack.
        /// </summary>
        Pack,

        /// <summary>
        /// One task of a pack, written pack/task.
        /// </summary>
        Task
    }
}
