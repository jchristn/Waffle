namespace Waffle.Subjects.ToolServer
{
    using System;

    /// <summary>
    /// A request that the tool server answers with an error status before it closes the connection.
    /// </summary>
    internal sealed class HttpFaultException : Exception
    {
        internal int Status { get; }

        internal HttpFaultException(int status, string message) : base(message)
        {
            Status = Guard.Setting(status, 400, 599);
        }
    }
}
