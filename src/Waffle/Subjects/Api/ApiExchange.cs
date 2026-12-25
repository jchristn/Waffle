namespace Waffle.Subjects.Api
{
    using System;
    using System.Text.Json;

    /// <summary>
    /// A parsed response and the measurements of the attempt that produced it.
    /// </summary>
    internal sealed class ApiExchange : IDisposable
    {
        internal JsonDocument Document { get; }

        internal SubjectExchange Exchange { get; }

        internal ApiExchange(JsonDocument document, SubjectExchange exchange)
        {
            Document = Guard.NotNull(document, nameof(document));
            Exchange = Guard.NotNull(exchange, nameof(exchange));
        }

        public void Dispose()
        {
            Document.Dispose();
        }
    }
}
