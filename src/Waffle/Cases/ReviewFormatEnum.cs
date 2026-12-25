namespace Waffle.Cases
{
    /// <summary>
    /// How a review reply states its findings.
    /// </summary>
    public enum ReviewFormatEnum
    {
        /// <summary>
        /// JSON when the reply holds a JSON object or starts like one, otherwise prose.
        /// </summary>
        Auto,

        /// <summary>
        /// One JSON object with a verdict and a list of findings. Text around the object is ignored.
        /// </summary>
        Json,

        /// <summary>
        /// A numbered or bulleted list of findings and a verdict line.
        /// </summary>
        Prose
    }
}
