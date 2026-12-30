using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace StarPrismPet
{
    public sealed class LoopbackServer : IDisposable
    {
        public const int MaxPayloadBytes = 65536;

        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;
        private string _token;
        private string _runtimePath;
        private int _port;

        public event Action<HookEvent> EventReceived;

        public int Port { get { return _port; } }
        public string Token { get { return _token; } }
        public string RuntimePath { get { return _runtimePath; } }

        public void Start(int preferredPort, string runtimeJsonPath)
        {
            if (_running) return;

            _token = GenerateHexToken(32);
            _runtimePath = runtimeJsonPath;

            try
            {
                _listener = new TcpListener(IPAddress.Loopback, preferredPort);
                _listener.Start();
            }
            catch (SocketException)
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
            }

            _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _running = true;

            Dictionary<string, object> rt = new Dictionary<string, object>();
            rt["port"] = _port;
            rt["token"] = _token;
            rt["pid"] = Process.GetCurrentProcess().Id;
            rt["startedAt"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            ThemeSync.WriteTextAtomic(_runtimePath, ThemeSync.FormatJson(rt, 0) + Environment.NewLine);

            _acceptThread = new Thread(AcceptLoop);
            _acceptThread.IsBackground = true;
            _acceptThread.Name = "StarPrismLoopbackServer";
            _acceptThread.Start();
        }

        public void Stop()
        {
            _running = false;
            try
            {
                if (_listener != null) _listener.Stop();
            }
            catch { }

            try
            {
                if (!string.IsNullOrEmpty(_runtimePath) && File.Exists(_runtimePath))
                    File.Delete(_runtimePath);
            }
            catch { }
        }

        public void Dispose()
        {
            Stop();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client = null;
                try
                {
                    client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch
                {
                    if (client != null)
                    {
                        try { client.Close(); } catch { }
                    }
                    if (!_running) break;
                }
            }
        }

        private void HandleClient(object state)
        {
            TcpClient client = (TcpClient)state;
            try
            {
                client.ReceiveTimeout = 1500;
                client.SendTimeout = 1500;
                using (NetworkStream stream = client.GetStream())
                {
                    byte[] headerBuf = new byte[8192];
                    int totalRead = 0;
                    int headerEnd = -1;

                    while (totalRead < headerBuf.Length)
                    {
                        int n = stream.Read(headerBuf, totalRead, headerBuf.Length - totalRead);
                        if (n <= 0) break;
                        totalRead += n;
                        headerEnd = FindDoubleCrlf(headerBuf, totalRead);
                        if (headerEnd >= 0) break;
                    }

                    if (headerEnd < 0)
                    {
                        WriteResponse(stream, 400, "Bad Request", "{\"error\":\"bad_headers\"}");
                        return;
                    }

                    string headerText = Encoding.ASCII.GetString(headerBuf, 0, headerEnd);
                    string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0)
                    {
                        WriteResponse(stream, 400, "Bad Request", "{\"error\":\"empty\"}");
                        return;
                    }

                    string[] reqParts = lines[0].Split(' ');
                    if (reqParts.Length < 2)
                    {
                        WriteResponse(stream, 400, "Bad Request", "{\"error\":\"bad_request_line\"}");
                        return;
                    }

                    string method = reqParts[0].ToUpperInvariant();
                    string reqPath = reqParts[1];
                    string providedToken = "";
                    int contentLength = 0;

                    for (int i = 1; i < lines.Length; i++)
                    {
                        int colon = lines[i].IndexOf(':');
                        if (colon <= 0) continue;
                        string hName = lines[i].Substring(0, colon).Trim();
                        string hVal = lines[i].Substring(colon + 1).Trim();
                        if (string.Equals(hName, "X-StarPrism-Token", StringComparison.OrdinalIgnoreCase))
                            providedToken = hVal;
                        else if (string.Equals(hName, "Content-Length", StringComparison.OrdinalIgnoreCase))
                            int.TryParse(hVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out contentLength);
                    }

                    if (!ConstantTimeEquals(providedToken, _token))
                    {
                        WriteResponse(stream, 403, "Forbidden", "{\"error\":\"forbidden\"}");
                        return;
                    }

                    if (contentLength < 0 || contentLength > MaxPayloadBytes)
                    {
                        WriteResponse(stream, 413, "Payload Too Large", "{\"error\":\"payload_too_large\"}");
                        return;
                    }

                    if (method != "POST" || !string.Equals(reqPath, "/event", StringComparison.Ordinal))
                    {
                        WriteResponse(stream, 404, "Not Found", "{\"error\":\"not_found\"}");
                        return;
                    }

                    int bodyStart = headerEnd + 4;
                    int alreadyBody = totalRead - bodyStart;
                    byte[] bodyBytes = new byte[contentLength];
                    if (alreadyBody > 0)
                    {
                        int toCopy = Math.Min(alreadyBody, contentLength);
                        Buffer.BlockCopy(headerBuf, bodyStart, bodyBytes, 0, toCopy);
                    }

                    int offset = Math.Min(Math.Max(0, alreadyBody), contentLength);
                    while (offset < contentLength)
                    {
                        int r = stream.Read(bodyBytes, offset, contentLength - offset);
                        if (r <= 0) break;
                        offset += r;
                    }

                    string bodyJson = Encoding.UTF8.GetString(bodyBytes, 0, offset);
                    HookEvent evt = ParseHookEvent(bodyJson);
                    Action<HookEvent> handler = EventReceived;
                    if (handler != null)
                        handler(evt);

                    WriteResponse(stream, 200, "OK", "{\"ok\":true}");
                }
            }
            catch
            {
                // Ignore malformed socket drops
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static HookEvent ParseHookEvent(string json)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> d = ser.Deserialize<Dictionary<string, object>>(json);
            HookEvent evt = new HookEvent();
            if (d == null) return evt;

            evt.EventName = GetStr(d, "event", "Unknown");
            evt.ConversationId = GetStr(d, "conversationId", "");
            evt.ModelName = GetStr(d, "modelName", "auto");
            evt.ToolName = GetStr(d, "toolName", "");
            evt.HasError = GetBool(d, "hasError", false);
            evt.TerminationReason = GetStr(d, "terminationReason", "");
            evt.TranscriptBytes = GetLong(d, "transcriptBytes", 0);
            evt.EstimatedTokens = GetLong(d, "estimatedTokens", 0);
            evt.Timestamp = GetStr(d, "timestamp", "");
            return evt;
        }

        private static void WriteResponse(NetworkStream stream, int code, string reason, string jsonBody)
        {
            byte[] body = Encoding.UTF8.GetBytes(jsonBody);
            string header = string.Format(
                CultureInfo.InvariantCulture,
                "HTTP/1.1 {0} {1}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {2}\r\nConnection: close\r\n\r\n",
                code, reason, body.Length);
            byte[] hBytes = Encoding.ASCII.GetBytes(header);
            stream.Write(hBytes, 0, hBytes.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static int FindDoubleCrlf(byte[] buf, int len)
        {
            for (int i = 0; i <= len - 4; i++)
            {
                if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10)
                    return i;
            }
            return -1;
        }

        private static bool ConstantTimeEquals(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static string GenerateHexToken(int byteLen)
        {
            byte[] buf = new byte[byteLen];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(buf);
            }
            StringBuilder sb = new StringBuilder(byteLen * 2);
            for (int i = 0; i < buf.Length; i++)
                sb.AppendFormat("{0:x2}", buf[i]);
            return sb.ToString();
        }

        private static string GetStr(Dictionary<string, object> d, string k, string defVal)
        {
            object v;
            if (d.TryGetValue(k, out v) && v != null) return v.ToString();
            return defVal;
        }

        private static bool GetBool(Dictionary<string, object> d, string k, bool defVal)
        {
            object v;
            if (d.TryGetValue(k, out v) && v != null)
            {
                bool b;
                if (bool.TryParse(v.ToString(), out b)) return b;
            }
            return defVal;
        }

        private static long GetLong(Dictionary<string, object> d, string k, long defVal)
        {
            object v;
            if (d.TryGetValue(k, out v) && v != null)
            {
                long l;
                if (long.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                    return l;
            }
            return defVal;
        }
    }
}
