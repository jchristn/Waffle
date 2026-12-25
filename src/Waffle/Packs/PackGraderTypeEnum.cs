namespace Waffle.Packs
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Kinds of task grader.
    /// </summary>
    [JsonConverter(typeof(PackGraderTypeConverter))]
    public enum PackGraderTypeEnum
    {
        /// <summary>
        /// Commands must exit with the expected codes.
        /// </summary>
        Command,

        /// <summary>
        /// Tests must pass, and must fail for every mutant.
        /// </summary>
        Mutation,

        /// <summary>
        /// Files must match byte for byte.
        /// </summary>
        ByteComparison,

        /// <summary>
        /// The output must mention seeded items without inventing others.
        /// </summary>
        SeededSet,

        /// <summary>
        /// A judge reads the output.
        /// </summary>
        Rubric
    }
}
