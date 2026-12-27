namespace Test.Shared.GeneratorsText
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// JSON text of a program, for the scripts that check the code keys.
    /// </summary>
    [JsonSerializable(typeof(string))]
    internal sealed partial class KeyTestJson : JsonSerializerContext
    {
    }
}
