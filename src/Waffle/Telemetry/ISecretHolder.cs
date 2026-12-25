namespace Waffle.Telemetry
{
    using System.Collections.Generic;

    /// <summary>
    /// A subject or judge that was given secret values, such as an API key. Telemetry masks them even when the host did
    /// not list them.
    /// </summary>
    internal interface ISecretHolder
    {
        IEnumerable<string> SecretValues { get; }
    }
}
