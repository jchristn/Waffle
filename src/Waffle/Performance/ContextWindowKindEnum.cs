namespace Waffle.Performance
{
    /// <summary>
    /// What a reported context size means, from strongest to weakest evidence.
    /// </summary>
    public enum ContextWindowKindEnum
    {
        /// <summary>
        /// The limit in effect for requests now.
        /// </summary>
        Served,

        /// <summary>
        /// A limit set for the model, which applies when it is loaded.
        /// </summary>
        Setting,

        /// <summary>
        /// The most the model supports. The server may serve less.
        /// </summary>
        ModelMaximum
    }
}
