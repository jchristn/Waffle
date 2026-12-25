namespace Waffle.Packs
{
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Writes grader types in camelCase, such as byteComparison.
    /// </summary>
    public class PackGraderTypeConverter : JsonStringEnumConverter<PackGraderTypeEnum>
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        public PackGraderTypeConverter() : base(JsonNamingPolicy.CamelCase, false)
        {
        }
    }
}
