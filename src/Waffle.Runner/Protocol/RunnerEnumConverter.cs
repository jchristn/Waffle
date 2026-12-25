namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Writes an enum as its camel case name and rejects numbers and unknown names.
    /// </summary>
    /// <typeparam name="T">Enum type.</typeparam>
    public sealed class RunnerEnumConverter<T> : JsonStringEnumConverter<T> where T : struct, Enum
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        public RunnerEnumConverter() : base(JsonNamingPolicy.CamelCase, false)
        {
        }
    }
}
