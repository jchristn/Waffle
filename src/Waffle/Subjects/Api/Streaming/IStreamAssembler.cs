namespace Waffle.Subjects.Api.Streaming
{
    using System.Text.Json;
    using System.Text.Json.Nodes;

    /// <summary>
    /// Rebuilds a provider's complete response from the events of a stream, so that streamed and complete responses are
    /// read by the same code. One instance reads one stream.
    /// </summary>
    internal interface IStreamAssembler
    {
        /// <summary>
        /// Whether the provider said the response is complete.
        /// </summary>
        bool Complete { get; }

        /// <summary>
        /// Take one event.
        /// </summary>
        /// <param name="data">Parsed event data; an object.</param>
        /// <returns>What it carried.</returns>
        StreamPartEnum Accept(JsonElement data);

        /// <summary>
        /// The complete response in the provider's non-streamed form.
        /// </summary>
        /// <returns>JSON object.</returns>
        JsonObject Build();
    }
}
