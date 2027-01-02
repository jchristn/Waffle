namespace Waffle.Subjects.ToolServer
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The MCP server of one session of a trial: streamable HTTP on a free port of 127.0.0.1. It offers the tools of the case
    /// and nothing else, carries the calls out with the same <see cref="SimulatedToolHost"/> that API subjects use, and keeps
    /// them in order. It answers only between <see cref="Begin"/> and <see cref="End"/>, and every episode gets a token of its
    /// own, so a process that outlived an earlier one cannot change anything. Calls that arrive together are carried out one
    /// after the other. Thread safe.
    /// </summary>
    internal sealed class CaseToolServer : IDisposable
    {
        internal const string Path = "/mcp";
        private readonly ToolEnvironment _Environment;
        private readonly ToolServerLimits _Limits;
        private readonly TcpListener _Listener;
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly HashSet<TcpClient> _Clients = new HashSet<TcpClient>();
        private readonly object _Lock = new object();
        private readonly List<ServedCall> _Calls = new List<ServedCall>();
        private readonly List<ToolDefinition> _Definitions;
        private readonly List<string> _Names;
        private readonly int _Port;
        private SimulatedToolHost _Host;
        private byte[]? _Token = null;
        private int _Turn = 0;
        private int _CallsOfTurn = 0;
        private bool _Listed = false;
        private bool _Reached = false;
        private bool _LimitReached = false;
        private bool _Disposed = false;

        private CaseToolServer(ToolEnvironment environment, ToolServerLimits limits)
        {
            _Environment = environment;
            _Limits = limits;
            _Host = new SimulatedToolHost(environment);
            _Definitions = _Host.Definitions;
            _Names = _Definitions.Select(d => d.Name).ToList();
            _Listener = new TcpListener(IPAddress.Loopback, 0);
            _Listener.Start();
            _Port = ((IPEndPoint)_Listener.LocalEndpoint).Port;
        }

        /// <summary>
        /// Address without the token.
        /// </summary>
        internal string Url
        {
            get { return "http://127.0.0.1:" + _Port.ToString(CultureInfo.InvariantCulture) + Path; }
        }

        /// <summary>
        /// Names of the tools.
        /// </summary>
        internal IReadOnlyList<string> ToolNames
        {
            get { return _Names; }
        }

        /// <summary>
        /// Whether a turn made more calls than the limit allows.
        /// </summary>
        internal bool LimitReached
        {
            get { lock (_Lock) return _LimitReached; }
        }

        /// <summary>
        /// Start a server.
        /// </summary>
        /// <param name="environment">Tools and files of the session. Not null.</param>
        /// <param name="limits">Limits, or null for the defaults.</param>
        /// <returns>The server.</returns>
        /// <exception cref="SandboxException">No local port could be opened.</exception>
        internal static CaseToolServer Start(ToolEnvironment environment, ToolServerLimits? limits = null)
        {
            ArgumentNullException.ThrowIfNull(environment);
            CaseToolServer ret;
            try
            {
                ret = new CaseToolServer(environment, limits ?? new ToolServerLimits());
            }
            catch (SocketException ex)
            {
                throw new SandboxException("Could not open a local port for the tools of the case: " + ex.Message, ex);
            }
            _ = ret.AcceptAsync();
            return ret;
        }

        /// <summary>
        /// Open the server for an episode. The first turn starts from the files of the case, also when it is repeated after a
        /// failure. A later turn keeps the state, because the harness continues a conversation that knows it.
        /// </summary>
        /// <param name="turn">Turn. Below zero counts as zero.</param>
        /// <returns>Address and token for the episode.</returns>
        internal ToolServerEndpoint Begin(int turn)
        {
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            lock (_Lock)
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                _Turn = Guard.AtLeastZero(turn);
                if (_Turn == 0)
                {
                    _Host = new SimulatedToolHost(_Environment);
                    _Calls.Clear();
                    _Listed = false;
                }
                _CallsOfTurn = 0;
                _LimitReached = false;
                _Reached = false;
                _Token = Encoding.ASCII.GetBytes(token);
            }
            return new ToolServerEndpoint(Url, token, _Names);
        }

        /// <summary>
        /// Close the server until the next episode.
        /// </summary>
        /// <returns>Whether the episode could use the tools: it reached the server, and the tools were listed in it or before.</returns>
        internal bool End()
        {
            lock (_Lock)
            {
                _Token = null;
                return _Reached && _Listed;
            }
        }

        /// <summary>
        /// The calls so far, in the order in which they were carried out.
        /// </summary>
        internal List<ServedCall> Calls()
        {
            lock (_Lock) return new List<ServedCall>(_Calls);
        }

        /// <summary>
        /// The files as they are now.
        /// </summary>
        internal Dictionary<string, string> Files()
        {
            lock (_Lock) return _Host.Files.Snapshot();
        }

        /// <summary>
        /// Stop the server and close its connections.
        /// </summary>
        public void Dispose()
        {
            List<TcpClient> open;
            lock (_Lock)
            {
                if (_Disposed) return;
                _Disposed = true;
                _Token = null;
                open = _Clients.ToList();
                _Clients.Clear();
            }
            _Stop.Cancel();
            _Listener.Stop();
            foreach (TcpClient client in open) client.Dispose();
        }

        /// <summary>
        /// Carry out a call for the protocol.
        /// </summary>
        /// <param name="name">Name as the harness sent it. Not null.</param>
        /// <param name="argumentsJson">Arguments. Not null.</param>
        /// <returns>Result.</returns>
        internal ToolExecutionResult Call(string name, string argumentsJson)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(argumentsJson);
            lock (_Lock)
            {
                if (_Token == null) return new ToolExecutionResult { Result = "Error: the task has ended.", IsError = true };
                if (_CallsOfTurn >= _Limits.MaxCallsPerTurn)
                {
                    _LimitReached = true;
                    return new ToolExecutionResult { Result = "Error: no more tool calls are possible in this turn.", IsError = true };
                }
                ToolCall call = new ToolCall { Id = "call_" + _Turn.ToString(CultureInfo.InvariantCulture) + "_" + _CallsOfTurn.ToString(CultureInfo.InvariantCulture), Name = ToolServerNames.Plain(name, _Names), ArgumentsJson = argumentsJson };
                _CallsOfTurn++;
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                ToolExecutionResult result = _Host.Execute(call);
                _Calls.Add(new ServedCall(_Turn, call, result, System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds));
                return result;
            }
        }

        /// <summary>
        /// The tools, for the protocol. Remembers that somebody asked.
        /// </summary>
        internal List<ToolDefinition> List()
        {
            lock (_Lock) _Listed = true;
            return _Definitions;
        }

        private async Task AcceptAsync()
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await _Listener.AcceptTcpClientAsync(_Stop.Token).ConfigureAwait(false);
                }
                catch (SocketException) when (!_Stop.IsCancellationRequested)
                {
                    // The other side gave up before the connection was taken.
                    continue;
                }
                catch (Exception ex) when (ex is OperationCanceledException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is SocketException)
                {
                    return;
                }
                bool take;
                lock (_Lock)
                {
                    take = !_Disposed && _Clients.Count < _Limits.MaxConnections;
                    if (take) _Clients.Add(client);
                }
                if (take) _ = ServeAsync(client);
                else client.Dispose();
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            try
            {
                client.NoDelay = true;
                HttpConnection connection = new HttpConnection(client.GetStream());
                bool open = true;
                while (open)
                {
                    using (CancellationTokenSource idle = CancellationTokenSource.CreateLinkedTokenSource(_Stop.Token))
                    {
                        idle.CancelAfter(TimeSpan.FromSeconds(_Limits.IdleTimeoutSeconds));
                        if (!await connection.WaitAsync(idle.Token).ConfigureAwait(false)) return;
                    }
                    using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(_Stop.Token))
                    {
                        limit.CancelAfter(TimeSpan.FromSeconds(_Limits.RequestTimeoutSeconds));
                        open = await AnswerAsync(connection, limit.Token).ConfigureAwait(false);
                        if (open) continue;
                        // Closing with unread bytes would reset the connection, and the client could lose the answer.
                        client.Client.Shutdown(SocketShutdown.Send);
                        await connection.DrainAsync(Math.Max(_Limits.MaxBodyBytes, 1024 * 1024), limit.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is OperationCanceledException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                // The harness ended, was too slow, or the trial is over. Nobody is left to tell.
            }
            finally
            {
                lock (_Lock) _Clients.Remove(client);
                client.Dispose();
            }
        }

        private async Task<bool> AnswerAsync(HttpConnection connection, CancellationToken token)
        {
            try
            {
                HttpHead head = await connection.ReadHeadAsync(token).ConfigureAwait(false);
                // Checked before the body is read, so that a stranger cannot make the server keep anything.
                Check(head);
                byte[] body = await connection.ReadBodyAsync(head, _Limits.MaxBodyBytes, token).ConfigureAwait(false);
                if (head.Method != "POST")
                {
                    // No stream of events is offered, and there is no session to end.
                    await connection.WriteAsync(405, null, head.KeepAlive, token).ConfigureAwait(false);
                    return head.KeepAlive;
                }
                int status;
                byte[]? answer = ToolServerProtocol.Answer(this, head.Header("MCP-Protocol-Version"), body, out status);
                await connection.WriteAsync(status, answer, head.KeepAlive, token).ConfigureAwait(false);
                return head.KeepAlive;
            }
            catch (HttpFaultException ex)
            {
                await connection.WriteAsync(ex.Status, null, false, token).ConfigureAwait(false);
                return false;
            }
        }

        private void Check(HttpHead head)
        {
            string port = ":" + _Port.ToString(CultureInfo.InvariantCulture);
            string? host = head.Header("Host");
            // A web page could reach the port through a name that leads to 127.0.0.1, but not without these two headers.
            if (host != "127.0.0.1" + port && host != "localhost" + port) throw new HttpFaultException(403, "Wrong host.");
            string? origin = head.Header("Origin");
            if (origin != null && origin != "http://127.0.0.1" + port && origin != "http://localhost" + port) throw new HttpFaultException(403, "Wrong origin.");
            string? given = null;
            if (head.Path == Path)
            {
                string? header = head.Header("Authorization");
                if (header != null && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) given = header.Substring(7).Trim();
            }
            else if (head.Path.StartsWith(Path + "/", StringComparison.Ordinal)) given = head.Path.Substring(Path.Length + 1);
            else throw new HttpFaultException(404, "Unknown path.");
            lock (_Lock)
            {
                if (given == null || _Token == null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), _Token)) throw new HttpFaultException(401, "Wrong token.");
                _Reached = true;
            }
        }
    }
}
