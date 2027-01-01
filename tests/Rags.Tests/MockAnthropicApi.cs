using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Rags.Tests;

/// <summary>A small web server that stands in for the Anthropic API: gives a fixed reply, and remembers the requests.</summary>
internal sealed class MockAnthropicApi : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string _reply;

    public MockAnthropicApi(string reply)
    {
        _reply = reply;
        Url = $"http://127.0.0.1:{FreePort()}";
        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        _ = AnswerAsync();
    }

    public string Url { get; }

    /// <summary>When true, the API says that it does not know the model.</summary>
    public bool Fails { get; init; }

    public List<JsonElement> Requests { get; } = [];

    public void Dispose() => _listener.Close();

        private async Task AnswerAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await _listener.GetContextAsync(); }
                catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }

                using var request = await JsonDocument.ParseAsync(context.Request.InputStream);
                Requests.Add(request.RootElement.Clone());

                context.Response.StatusCode = Fails ? 404 : 200;
                context.Response.ContentType = "application/json";
                context.Response.Close(Encoding.UTF8.GetBytes(Fails ? Error() : Message()), willBlock: false);
            }
        }

        private string Message() => JsonSerializer.Serialize(new
        {
            id = "msg_1",
            type = "message",
            role = "assistant",
            model = "mock-model",
            content = new[] { new { type = "text", text = _reply } },
            stop_reason = "end_turn",
            stop_sequence = (string?)null,
            usage = new { input_tokens = 1, output_tokens = 1 },
        });

        private static string Error() => JsonSerializer.Serialize(new
        {
            type = "error",
            error = new { type = "not_found_error", message = "no such model" },
        });

        private static int FreePort()
        {
            using var socket = new TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            return ((IPEndPoint)socket.LocalEndpoint).Port;
        }
}
