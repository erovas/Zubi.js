using System.Collections.Specialized;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;

namespace Zubi.js.Bridge.Shims
{
    /// <summary>
    /// Reemplazo de <see cref="System.Net.HttpListener"/> sobre <see cref="TcpListener"/>.
    /// </summary>
    internal sealed class TcpHttpListener : IDisposable
    {
        private readonly List<string> _prefixes = new();
        private TcpListener? _listener;
        private CancellationTokenSource? _cts;
        private Channel<HttpListenerContext>? _queue;
        private volatile bool _listening;

        public IList<string> Prefixes => _prefixes;

        public bool IsListening => _listening;

        public void Start()
        {
            if (_listening) throw new InvalidOperationException("Listener already started.");
            if (_prefixes.Count == 0) throw new InvalidOperationException("No prefixes configured.");

            var (address, port) = ParsePrefix(_prefixes[0]);
            _queue = Channel.CreateUnbounded<HttpListenerContext>();
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(address, port);
            _listener.Start();
            _listening = true;
            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
        }

        public void Stop()
        {
            _listening = false;
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
            try { _queue?.Writer.TryComplete(); } catch { }
        }

        public void Dispose() => Stop();

        public Task<HttpListenerContext> GetContextAsync()
        {
            return _queue!.Reader.ReadAsync().AsTask();
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener!.AcceptTcpClientAsync(ct);
                    client.NoDelay = true;   // ← desactiva Nagle (TCP_NODELAY)
                }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }
                catch { break; }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var stream = client.GetStream();
                        var request = await ParseRequestAsync(stream, ct);
                        var response = new HttpListenerResponse(stream);
                        var context = new HttpListenerContext(client, request, response, stream);
                        await _queue!.Writer.WriteAsync(context, ct);
                    }
                    catch
                    {
                        try { client.Close(); } catch { }
                    }
                });
            }
        }

        private static (IPAddress, int) ParsePrefix(string prefix)
        {
            const string scheme = "http://";
            if (!prefix.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException($"Only 'http://' prefixes are supported: {prefix}");

            // Extraer "host:port" descartando la ruta final ("/")
            var rest = prefix.Substring(scheme.Length);
            var slash = rest.IndexOf('/');
            if (slash >= 0)
                rest = rest.Substring(0, slash);

            string host;
            int port;

            var lastColon = rest.LastIndexOf(':');
            if (lastColon >= 0)
            {
                host = rest.Substring(0, lastColon);
                if (!int.TryParse(rest.AsSpan(lastColon + 1), out port))
                    throw new UriFormatException($"Invalid port in prefix: {prefix}");
            }
            else
            {
                host = rest;
                port = 80;
            }

            IPAddress addr;
            if (string.IsNullOrEmpty(host)
                || host == "+"
                || host == "*"
                || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            {
                // Semántica HttpListener: '+' y '*' = todas las interfaces
                addr = IPAddress.Any;
            }
            else if (!IPAddress.TryParse(host, out addr!))
            {
                addr = Dns.GetHostAddresses(host)
                    .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                    ?? IPAddress.Loopback;
            }

            return (addr, port);
        }

        // Lee en bloques y busca \r\n\r\n con solapamiento de 3 bytes entre lecturas.
        // El posible "sobrante" (cuerpo POST / primeros frames WS) se descarta:
        // - En HTTP normal no procesamos body.
        // - En WebSocket, el cliente NO puede enviar frames antes de recibir el 101 (RFC 6455 §4.1).
        private static async Task<HttpListenerRequest> ParseRequestAsync(NetworkStream stream, CancellationToken ct)
        {
            var readBuffer = new byte[8192];
            var headerBuffer = new byte[1024];
            int headerLen = 0;

            while (true)
            {
                int n = await stream.ReadAsync(readBuffer.AsMemory(0, readBuffer.Length), ct);
                if (n == 0) 
                    throw new EndOfStreamException("Connection closed while reading headers.");

                int prevLen = headerLen;
                if (headerLen + n > headerBuffer.Length)
                    Array.Resize(ref headerBuffer, Math.Max(headerBuffer.Length * 2, headerLen + n));

                Buffer.BlockCopy(readBuffer, 0, headerBuffer, headerLen, n);
                headerLen += n;

                // Buscar \r\n\r\n desde 3 bytes antes del bloque anterior (por si el delimitador cruza el borde)
                int searchStart = Math.Max(0, prevLen - 3);
                int headerEnd = -1;
                for (int i = searchStart; i <= headerLen - 4; i++)
                {
                    if (headerBuffer[i] == (byte)'\r' && headerBuffer[i + 1] == (byte)'\n' && headerBuffer[i + 2] == (byte)'\r' && headerBuffer[i + 3] == (byte)'\n')
                    {
                        headerEnd = i + 4;
                        break;
                    }
                }

                if (headerEnd < 0)
                {
                    if (headerLen > 65536) 
                        throw new InvalidOperationException("Request headers too large.");

                    continue;
                }

                // Parsear la cabecera (sin el \r\n\r\n final)
                var text = Encoding.ASCII.GetString(headerBuffer, 0, headerEnd - 4);
                var lines = text.Split("\r\n");
                if (lines.Length == 0) 
                    throw new InvalidOperationException("Empty request.");

                var requestLine = lines[0].Split(' ');
                if (requestLine.Length < 3) 
                    throw new InvalidOperationException("Malformed request line.");

                var method = requestLine[0];
                var target = requestLine[1];

                var headers = new NameValueCollection(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (string.IsNullOrEmpty(line)) 
                        continue;

                    int colon = line.IndexOf(':');
                    if (colon <= 0) 
                        continue;

                    headers.Add(line.Substring(0, colon).Trim(), line.Substring(colon + 1).Trim());
                }

                Uri url;
                if (Uri.TryCreate(target, UriKind.Absolute, out var abs) && (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
                    url = abs;
                else
                    url = new Uri($"http://{headers["Host"] ?? "localhost"}{target}");

                return new HttpListenerRequest(method, url, headers, ParseQueryString(url.Query));
            }
        }

        private static NameValueCollection ParseQueryString(string? query)
        {
            var nvc = new NameValueCollection(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(query)) return nvc;
            if (query[0] == '?') query = query.Substring(1);
            if (query.Length == 0) return nvc;

            foreach (var pair in query.Split('&'))
            {
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string key, value;
                if (eq < 0) { key = pair; value = ""; }
                else { key = pair.Substring(0, eq); value = pair.Substring(eq + 1); }
                key = Uri.UnescapeDataString(key.Replace('+', ' '));
                value = Uri.UnescapeDataString(value.Replace('+', ' '));
                nvc.Add(key, value);
            }

            return nvc;
        }
    }
}