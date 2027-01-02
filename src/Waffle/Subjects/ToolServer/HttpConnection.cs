namespace Waffle.Subjects.ToolServer
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The part of HTTP/1.1 that an MCP client needs: requests with a body of known length or in chunks, one after the other on
    /// a connection. HttpListener is not used, because it cannot pick a free port itself and needs an administrator for
    /// 127.0.0.1 on Windows. Not thread safe: one request at a time.
    /// </summary>
    internal sealed class HttpConnection
    {
        private const int _MaxHeadBytes = 32 * 1024;
        private readonly Stream _Stream;
        private readonly byte[] _Buffer = new byte[8192];
        private int _Start = 0;
        private int _End = 0;

        internal HttpConnection(Stream stream)
        {
            _Stream = Guard.NotNull(stream);
        }

        /// <summary>
        /// Wait until the next request starts.
        /// </summary>
        /// <returns>False when the other side closed the connection.</returns>
        internal async Task<bool> WaitAsync(CancellationToken token)
        {
            return _Start < _End || await FillAsync(token).ConfigureAwait(false);
        }

        internal async Task<HttpHead> ReadHeadAsync(CancellationToken token)
        {
            int left = _MaxHeadBytes;
            string line = await ReadLineAsync(left, token).ConfigureAwait(false);
            left -= line.Length + 2;
            string[] parts = line.Split(' ');
            if (parts.Length != 3 || parts[0].Length == 0 || !parts[1].StartsWith('/')) throw new HttpFaultException(400, "Bad request line.");
            if (parts[2] != "HTTP/1.1" && parts[2] != "HTTP/1.0") throw new HttpFaultException(505, "Only HTTP/1.1 is supported.");
            Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (true)
            {
                line = await ReadLineAsync(left, token).ConfigureAwait(false);
                left -= line.Length + 2;
                if (line.Length == 0) break;
                int colon = line.IndexOf(':', StringComparison.Ordinal);
                if (colon < 1 || line.Take(colon).Any(c => c <= ' ')) throw new HttpFaultException(400, "Bad header.");
                string name = line.Substring(0, colon);
                string value = line.Substring(colon + 1).Trim();
                headers[name] = headers.TryGetValue(name, out string? before) ? before + "," + value : value;
            }
            bool close = headers.TryGetValue("Connection", out string? connection) && connection.Contains("close", StringComparison.OrdinalIgnoreCase);
            return new HttpHead(parts[0], parts[1], parts[2] == "HTTP/1.1" && !close, headers);
        }

        internal async Task<byte[]> ReadBodyAsync(HttpHead head, int maxBytes, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(head);
            maxBytes = Guard.AtLeastZero(maxBytes);
            string? coding = head.Header("Transfer-Encoding");
            string? length = head.Header("Content-Length");
            if (coding != null && (length != null || !String.Equals(coding, "chunked", StringComparison.OrdinalIgnoreCase))) throw new HttpFaultException(400, "Bad length of the body.");
            long size = 0;
            if (length != null && !Int64.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out size)) throw new HttpFaultException(400, "Bad length of the body.");
            if (size > maxBytes) throw new HttpFaultException(413, "The request is too large.");
            if (coding == null && size == 0) return Array.Empty<byte>();
            if (String.Equals(head.Header("Expect"), "100-continue", StringComparison.OrdinalIgnoreCase))
            {
                await _Stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"), token).ConfigureAwait(false);
                await _Stream.FlushAsync(token).ConfigureAwait(false);
            }
            using (MemoryStream body = new MemoryStream())
            {
                if (coding == null)
                {
                    await CopyAsync(body, (int)size, token).ConfigureAwait(false);
                    return body.ToArray();
                }
                while (true)
                {
                    string line = (await ReadLineAsync(1024, token).ConfigureAwait(false)).Split(';')[0].Trim();
                    int chunk;
                    if (!Int32.TryParse(line, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out chunk) || chunk < 0) throw new HttpFaultException(400, "Bad chunk.");
                    if (chunk > maxBytes - body.Length) throw new HttpFaultException(413, "The request is too large.");
                    if (chunk == 0) break;
                    await CopyAsync(body, chunk, token).ConfigureAwait(false);
                    if ((await ReadLineAsync(2, token).ConfigureAwait(false)).Length > 0) throw new HttpFaultException(400, "Bad chunk.");
                }
                int left = _MaxHeadBytes;
                while (true)
                {
                    string trailer = await ReadLineAsync(left, token).ConfigureAwait(false);
                    if (trailer.Length == 0) return body.ToArray();
                    left -= trailer.Length + 2;
                }
            }
        }

        /// <summary>
        /// Read and forget what the other side still sends, until it closes or the limit is reached.
        /// </summary>
        internal async Task DrainAsync(int maxBytes, CancellationToken token)
        {
            maxBytes = Guard.AtLeastZero(maxBytes);
            while (maxBytes > 0 && await FillAsync(token).ConfigureAwait(false)) maxBytes -= _End;
            _Start = _End;
        }

        /// <summary>
        /// Answer a request.
        /// </summary>
        /// <param name="status">Status.</param>
        /// <param name="json">Body, or null for none.</param>
        /// <param name="keepAlive">Whether the connection stays open.</param>
        /// <param name="token">Cancellation token.</param>
        internal async Task WriteAsync(int status, byte[]? json, bool keepAlive, CancellationToken token)
        {
            Guard.Setting(status, 200, 599);
            StringBuilder head = new StringBuilder("HTTP/1.1 ").Append(status.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(Reason(status)).Append("\r\n");
            if (json != null) head.Append("Content-Type: application/json\r\n");
            if (status == 405) head.Append("Allow: POST\r\n");
            head.Append("Content-Length: ").Append((json?.Length ?? 0).ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            head.Append("Cache-Control: no-store\r\nConnection: ").Append(keepAlive ? "keep-alive" : "close").Append("\r\n\r\n");
            byte[] first = Encoding.ASCII.GetBytes(head.ToString());
            byte[] all = new byte[first.Length + (json?.Length ?? 0)];
            first.CopyTo(all, 0);
            json?.CopyTo(all, first.Length);
            await _Stream.WriteAsync(all, token).ConfigureAwait(false);
            await _Stream.FlushAsync(token).ConfigureAwait(false);
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 202: return "Accepted";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 408: return "Request Timeout";
                case 413: return "Content Too Large";
                case 431: return "Request Header Fields Too Large";
                case 503: return "Service Unavailable";
                case 505: return "HTTP Version Not Supported";
                default: return "Error";
            }
        }

        private async Task<bool> FillAsync(CancellationToken token)
        {
            _Start = 0;
            _End = await _Stream.ReadAsync(_Buffer, token).ConfigureAwait(false);
            return _End > 0;
        }

        private async Task CopyAsync(Stream to, int count, CancellationToken token)
        {
            while (count > 0)
            {
                if (_Start == _End && !await FillAsync(token).ConfigureAwait(false)) throw new EndOfStreamException("The connection closed inside a request.");
                int n = Math.Min(count, _End - _Start);
                to.Write(_Buffer, _Start, n);
                _Start += n;
                count -= n;
            }
        }

        private async Task<string> ReadLineAsync(int max, CancellationToken token)
        {
            StringBuilder line = new StringBuilder();
            while (true)
            {
                if (_Start == _End && !await FillAsync(token).ConfigureAwait(false)) throw new EndOfStreamException("The connection closed inside a request.");
                char c = (char)_Buffer[_Start++];
                if (c == '\n') break;
                if (line.Length >= max) throw new HttpFaultException(431, "The headers are too large.");
                line.Append(c);
            }
            if (line.Length > 0 && line[line.Length - 1] == '\r') line.Length--;
            return line.ToString();
        }
    }
}
