namespace Test.Shared.Runner
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Writes strings as JSON without reflection.
    /// </summary>
    [JsonSerializable(typeof(string))]
    public partial class StringJsonContext : JsonSerializerContext
    {
    }
}
