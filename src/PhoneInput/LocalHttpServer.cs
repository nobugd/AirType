using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PhoneInput
{
    internal sealed class SyncRequest
    {
        public string Id;
        public string Session;
        public string Action;
        public string Text;
        public int Version;
        public int Prefix;
        public int Suffix;

        public static SyncRequest Parse(bool live, Dictionary<string, string> headers, byte[] body)
        {
            SyncRequest request = new SyncRequest();
            string enter;
            if (!headers.TryGetValue("x-request-id", out request.Id) ||
                string.IsNullOrWhiteSpace(request.Id) || request.Id.Length > 80) return null;
            request.Action = headers.TryGetValue("x-press-enter", out enter) && enter == "1" ? "enter" : "send";
            if (live)
            {
                if (!headers.TryGetValue("x-sync-session", out request.Session) ||
                    string.IsNullOrWhiteSpace(request.Session) || request.Session.Length > 80 ||
                    !headers.TryGetValue("x-sync-action", out request.Action) ||
                    !ReadNumber(headers, "x-sync-version", out request.Version) ||
                    !ReadNumber(headers, "x-sync-prefix", out request.Prefix) ||
                    !ReadNumber(headers, "x-sync-suffix", out request.Suffix)) return null;
                switch (request.Action)
                {
                    case "check": case "abort":
                        if (body.Length != 0 || request.Prefix != 0 || request.Suffix != 0) return null;
                        break;
                    case "update": case "enter": case "stop": break;
                    default: return null;
                }
            }
            try { request.Text = new UTF8Encoding(false, true).GetString(body); }
            catch (DecoderFallbackException) { return null; }
            return request;
        }

        private static bool ReadNumber(Dictionary<string, string> headers, string name, out int value)
        {
            value = 0;
            string raw;
            return headers.TryGetValue(name, out raw) &&
                int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }

    internal sealed class SyncResult
    {
        public int Status;
        public string Error;
        public int Version;

        public static SyncResult Success(int version)
        {
            return new SyncResult { Status = 200, Version = version };
        }

        public static SyncResult Failure(int status, string error)
        {
            return new SyncResult { Status = status, Error = error };
        }
    }

    internal sealed class LocalHttpServer : IDisposable
    {
        public const int DefaultPort = 45873;

        private const int MaxHeaderBytes = 16384;
        private const int MaxBodyBytes = 65536;
        private const int MaxActiveClients = 64;
        private const string StaticSecurityPolicy =
            "Content-Security-Policy: default-src 'none'; style-src 'self'; script-src 'self'; img-src 'self' data:; connect-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'\r\n";

        private readonly TcpListener _listener;
        private readonly Thread _acceptThread;
        private readonly Func<string> _tokenProvider;
        private readonly LiveSyncSession _input;
        private readonly int _port;
        private volatile bool _disposed;
        private int _activeClients;
        private long _lastClientActivityTimestamp = -1;

        public LocalHttpServer(int preferredPort, Func<string> tokenProvider, Action<string> onCompleted, IPAddress bindAddress = null)
        {
            _tokenProvider = tokenProvider;
            _input = new LiveSyncSession(tokenProvider, onCompleted);

            TcpListener listener = null;
            int chosenPort = 0;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                int candidatePort = attempt == 11 ? 0 : preferredPort + attempt;
                TcpListener candidate = null;
                try
                {
                    candidate = new TcpListener(bindAddress ?? IPAddress.Any, candidatePort);
                    candidate.Start();
                    listener = candidate;
                    chosenPort = ((IPEndPoint)candidate.LocalEndpoint).Port;
                    break;
                }
                catch (SocketException)
                {
                    if (candidate != null)
                    {
                        try { candidate.Stop(); } catch { }
                    }
                }
            }

            if (listener == null)
            {
                throw new InvalidOperationException("没有可用的本地端口。");
            }

            _listener = listener;
            _port = chosenPort;
            _acceptThread = new Thread(AcceptLoop);
            _acceptThread.IsBackground = true;
            _acceptThread.Name = "PhoneInput HTTP";
            _acceptThread.Start();
        }

        public int Port
        {
            get { return _port; }
        }

        public long LastClientActivityTimestamp
        {
            get { return Interlocked.Read(ref _lastClientActivityTimestamp); }
        }

        public void ResetClientActivity()
        {
            Interlocked.Exchange(ref _lastClientActivityTimestamp, -1);
        }

        private void MarkClientActivity(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return;
            }
            string expected = _tokenProvider == null ? null : _tokenProvider();
            if (string.IsNullOrEmpty(expected) || !string.Equals(token, expected, StringComparison.Ordinal))
            {
                return;
            }
            Interlocked.Exchange(ref _lastClientActivityTimestamp, Stopwatch.GetTimestamp());
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            try { _listener.Stop(); } catch { }

            if (_acceptThread != null && _acceptThread.IsAlive && Thread.CurrentThread != _acceptThread)
            {
                try { _acceptThread.Join(600); } catch { }
            }
        }

        private void AcceptLoop()
        {
            while (!_disposed)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (SocketException)
                {
                    if (_disposed)
                    {
                        break;
                    }
                    continue;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (InvalidOperationException)
                {
                    break;
                }

                ThreadPool.QueueUserWorkItem(HandleClientEntry, client);
            }
        }

        private void HandleClientEntry(object state)
        {
            TcpClient client = (TcpClient)state;
            if (Interlocked.Increment(ref _activeClients) > MaxActiveClients)
            {
                Interlocked.Decrement(ref _activeClients);
                try { client.Close(); } catch { }
                return;
            }

            try
            {
                HandleClient(client);
            }
            catch
            {
                // A dropped phone connection must never take down the listener.
            }
            finally
            {
                try { client.Close(); } catch { }
                Interlocked.Decrement(ref _activeClients);
            }
        }

        private void HandleClient(TcpClient client)
        {
            try { client.NoDelay = true; } catch { }
            client.ReceiveTimeout = 6000;
            client.SendTimeout = 6000;

            using (NetworkStream stream = client.GetStream())
            {
                byte[] headerBuffer = new byte[MaxHeaderBytes + 4];
                int headerLength = 0;
                int headerEnd = -1;

                while (headerEnd < 0)
                {
                    if (headerLength >= headerBuffer.Length)
                    {
                        SendApiError(stream, 431, "请求内容过大。");
                        return;
                    }

                    int read;
                    try
                    {
                        read = stream.Read(headerBuffer, headerLength, headerBuffer.Length - headerLength);
                    }
                    catch (IOException)
                    {
                        return;
                    }

                    if (read <= 0)
                    {
                        return;
                    }

                    int scanFrom = Math.Max(0, headerLength - 3);
                    headerLength += read;
                    headerEnd = FindHeaderEnd(headerBuffer, scanFrom, headerLength);

                    if (headerEnd < 0 && headerLength >= MaxHeaderBytes)
                    {
                        SendApiError(stream, 431, "请求内容过大。");
                        return;
                    }
                }

                string headerText = Encoding.ASCII.GetString(headerBuffer, 0, headerEnd);
                string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length == 0)
                {
                    SendApiError(stream, 400, "请求格式不正确。");
                    return;
                }

                string[] requestLine = lines[0].Split(new char[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
                if (requestLine.Length < 2)
                {
                    SendApiError(stream, 400, "请求格式不正确。");
                    return;
                }

                string method = requestLine[0].ToUpperInvariant();
                string target = requestLine[1];

                Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int colon = line.IndexOf(':');
                    if (colon <= 0)
                    {
                        continue;
                    }
                    string name = line.Substring(0, colon).Trim();
                    string value = line.Substring(colon + 1).Trim();
                    if (name.Length > 0)
                    {
                        headers[name] = value;
                    }
                }

                int contentLength = 0;
                string lengthHeader;
                if (headers.TryGetValue("content-length", out lengthHeader))
                {
                    if (!int.TryParse(lengthHeader, NumberStyles.None, CultureInfo.InvariantCulture, out contentLength) || contentLength < 0)
                    {
                        SendApiError(stream, 400, "请求格式不正确。");
                        return;
                    }
                }

                string transferEncoding;
                if (headers.TryGetValue("transfer-encoding", out transferEncoding) &&
                    transferEncoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    SendApiError(stream, 400, "请求格式不正确。");
                    return;
                }

                string contentType;
                headers.TryGetValue("content-type", out contentType);

                if (contentLength > MaxBodyBytes)
                {
                    SendApiError(stream, 413, "内容太长了，最多支持 10000 字。");
                    return;
                }

                byte[] body = new byte[contentLength];
                int bodyStart = headerEnd + 4;
                int available = headerLength - bodyStart;
                int copied = Math.Min(contentLength, Math.Max(0, available));
                if (copied > 0)
                {
                    Buffer.BlockCopy(headerBuffer, bodyStart, body, 0, copied);
                }

                int received = copied;
                while (received < contentLength)
                {
                    int read;
                    try
                    {
                        read = stream.Read(body, received, contentLength - received);
                    }
                    catch (IOException)
                    {
                        return;
                    }
                    if (read <= 0)
                    {
                        SendApiError(stream, 400, "请求内容不完整。");
                        return;
                    }
                    received += read;
                }

                string path = ExtractPath(target);
                Route(stream, method, path, headers, contentType, body);
            }
        }

        private void Route(NetworkStream stream, string method, string path, Dictionary<string, string> headers, string contentType, byte[] body)
        {
            bool isGet = method == "GET";
            bool isHead = method == "HEAD";
            bool isPost = method == "POST";

            if (path == "/")
            {
                if (!isGet && !isHead) { SendApiError(stream, 405, "请求方法不支持。"); return; }
                SendResponse(stream, 200, "text/html; charset=utf-8", MobileAssets.Index, StaticSecurityPolicy, !isHead);
                return;
            }

            if (path == "/app.css")
            {
                if (!isGet && !isHead) { SendApiError(stream, 405, "请求方法不支持。"); return; }
                SendResponse(stream, 200, "text/css; charset=utf-8", MobileAssets.Css, StaticSecurityPolicy, !isHead);
                return;
            }

            if (path == "/app.js" || path == "/corners.js")
            {
                if (!isGet && !isHead) { SendApiError(stream, 405, "请求方法不支持。"); return; }
                byte[] script = path == "/app.js" ? MobileAssets.Js : MobileAssets.Corners;
                SendResponse(stream, 200, "application/javascript; charset=utf-8", script, StaticSecurityPolicy, !isHead);
                return;
            }

            if (path == "/favicon.ico")
            {
                SendEmpty(stream, 204);
                return;
            }

            if (path == "/api/ping")
            {
                if (!isPost) { SendApiError(stream, 405, "请求方法不支持。"); return; }
                if (!IsAuthorized(headers)) { SendApiError(stream, 401, "二维码已失效，请重新扫描电脑上的二维码。"); return; }
                if (!OriginAllowed(headers)) { SendApiError(stream, 403, "不允许的请求来源。"); return; }
                string pingToken;
                headers.TryGetValue("x-token", out pingToken);
                MarkClientActivity(pingToken);
                bool ready = false;
                if (headers.ContainsKey("x-check-focus"))
                {
                    try { ready = TextInjector.VerifyTarget(TextInjector.CaptureFocus(), true); }
                    catch { /* A failed preview must not mark the phone offline. */ }
                }
                SendJson(stream, 200, ready ? "{\"ok\":true,\"ready\":true}" : "{\"ok\":true,\"ready\":false}");
                return;
            }

            if (path == "/api/send" || path == "/api/sync")
            {
                if (!isPost) { SendApiError(stream, 405, "请求方法不支持。"); return; }
                if (!IsAuthorized(headers)) { SendApiError(stream, 401, "二维码已失效，请重新扫描。"); return; }
                if (!OriginAllowed(headers)) { SendApiError(stream, 403, "不允许的请求来源。"); return; }
                if (string.IsNullOrEmpty(contentType) || !contentType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase))
                {
                    SendApiError(stream, 415, "请求格式不正确。");
                    return;
                }
                SyncRequest request = SyncRequest.Parse(path == "/api/sync", headers, body);
                if (request == null)
                {
                    SendApiError(stream, 400, "请求格式或版本不匹配，请保留草稿后重新扫码。");
                    return;
                }
                string token = headers["x-token"];
                MarkClientActivity(token);
                SyncResult result = _input.Apply(token, request);
                if (result.Status != 200)
                {
                    SendApiError(stream, result.Status, result.Error);
                    return;
                }
                SendJson(stream, 200, "{\"ok\":true,\"version\":" +
                    result.Version.ToString(CultureInfo.InvariantCulture) + "}");
                return;
            }

            if (path.StartsWith("/api/", StringComparison.Ordinal))
            {
                SendApiError(stream, 404, "接口不存在。");
                return;
            }

            if (!isGet && !isHead)
            {
                SendApiError(stream, 405, "请求方法不支持。");
                return;
            }

            byte[] notFound = Encoding.UTF8.GetBytes("未找到页面。");
            SendResponse(stream, 404, "text/plain; charset=utf-8", notFound, null, !isHead);
        }

        private bool IsAuthorized(Dictionary<string, string> headers)
        {
            string supplied;
            if (!headers.TryGetValue("x-token", out supplied) || string.IsNullOrEmpty(supplied))
            {
                return false;
            }

            string expected = _tokenProvider == null ? null : _tokenProvider();
            if (string.IsNullOrEmpty(expected))
            {
                return false;
            }

            byte[] a = Encoding.UTF8.GetBytes(supplied);
            byte[] b = Encoding.UTF8.GetBytes(expected);
            int diff = a.Length ^ b.Length;
            int count = Math.Min(a.Length, b.Length);
            for (int i = 0; i < count; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private static bool OriginAllowed(Dictionary<string, string> headers)
        {
            string origin;
            if (!headers.TryGetValue("origin", out origin) || string.IsNullOrEmpty(origin))
            {
                return true;
            }

            string host;
            if (!headers.TryGetValue("host", out host) || string.IsNullOrEmpty(host))
            {
                return false;
            }

            return string.Equals(origin, "http://" + host, StringComparison.OrdinalIgnoreCase);
        }

        private static string ExtractPath(string target)
        {
            if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    target = new Uri(target).PathAndQuery;
                }
                catch
                {
                    return "/";
                }
            }

            int query = target.IndexOf('?');
            if (query >= 0)
            {
                target = target.Substring(0, query);
            }
            int fragment = target.IndexOf('#');
            if (fragment >= 0)
            {
                target = target.Substring(0, fragment);
            }
            return target.Length == 0 ? "/" : target;
        }

        private static int FindHeaderEnd(byte[] buffer, int start, int length)
        {
            for (int i = start; i + 3 < length; i++)
            {
                if (buffer[i] == 13 && buffer[i + 1] == 10 && buffer[i + 2] == 13 && buffer[i + 3] == 10)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void SendApiError(NetworkStream stream, int status, string message)
        {
            SendJson(stream, status, "{\"ok\":false,\"error\":\"" + JsonEscape(message) + "\"}");
        }

        private static void SendJson(NetworkStream stream, int status, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            SendResponse(stream, status, "application/json; charset=utf-8", body, null, true);
        }

        private static void SendEmpty(NetworkStream stream, int status)
        {
            SendResponse(stream, status, null, new byte[0], null, true);
        }

        private static void SendResponse(NetworkStream stream, int status, string contentType, byte[] body, string extraHeaders, bool includeBody)
        {
            if (body == null)
            {
                body = new byte[0];
            }

            StringBuilder sb = new StringBuilder(256);
            sb.Append("HTTP/1.1 ").Append(status).Append(' ').Append(ReasonPhrase(status)).Append("\r\n");
            if (contentType != null)
            {
                sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
            }
            sb.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            sb.Append("Connection: close\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("X-Content-Type-Options: nosniff\r\n");
            sb.Append("Referrer-Policy: no-referrer\r\n");
            sb.Append("X-Frame-Options: DENY\r\n");
            if (!string.IsNullOrEmpty(extraHeaders))
            {
                sb.Append(extraHeaders);
            }
            sb.Append("\r\n");

            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            stream.Write(head, 0, head.Length);
            if (includeBody && body.Length > 0)
            {
                stream.Write(body, 0, body.Length);
            }
            stream.Flush();
        }

        private static string ReasonPhrase(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 204: return "No Content";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 409: return "Conflict";
                case 412: return "Precondition Failed";
                case 413: return "Payload Too Large";
                case 415: return "Unsupported Media Type";
                case 422: return "Unprocessable Entity";
                case 431: return "Request Header Fields Too Large";
                case 500: return "Internal Server Error";
                default: return "Response";
            }
        }

        private static string JsonEscape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(value.Length + 16);
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20 || c == 0x7F || c == '<' || c == '>' || c == '&' || c == '\u2028' || c == '\u2029')
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
