using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Heico.Tests.Fakes;

internal sealed class FakeLlama : IDisposable
{
    public FakeLlama(int? port = null)
    {
        Port = port ?? TestConfig.FreePort();
        Url = new Uri($"http://127.0.0.1:{Port}/");
        _listener = new HttpListener();
        _listener.Prefixes.Add(Url.ToString());
        _listener.Start();
        _serveLoop = Task.Run(ServeLoopAsync);
    }

    public int Port { get; }

    public Uri Url { get; }

    public string ModelId { get; set; } = "test-model";

    public string[] Aliases { get; set; } = ["test-model"];

    public int ContextSize { get; set; } = 4096;

    public int TrainContextSize { get; set; } = 32768;

    public int TotalSlots { get; set; } = 4;

    public int BusySlots { get; set; }

    public bool Loading { get; set; }

    public bool RequireKey { get; set; }

    public bool SlotsDisabled { get; set; }

    public TimeSpan Delay { get; set; }

    public void Override(string path, int status, string body)
    {
        _overrides[path] = (status, body);
    }

    public int Calls(string path)
    {
        return _calls.GetValueOrDefault(path);
    }

    public void Dispose()
    {
        _listener.Close();
        _serveLoop.Wait();
    }

    private async Task ServeLoopAsync()
    {
        while (true)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception)
            {
                return;
            }

            _ = Task.Run(() => AnswerAsync(context));
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        var path = context.Request.Url!.AbsolutePath;
        _calls.AddOrUpdate(path, 1, (_, count) => count + 1);
        try
        {
            if (Delay > TimeSpan.Zero)
                await Task.Delay(Delay);

            var (status, body) = Answer(path);
            var bytes = Encoding.UTF8.GetBytes(body);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
        catch (Exception)
        {
            context.Response.Abort();
        }
    }

    private (int Status, string Body) Answer(string path)
    {
        if (_overrides.TryGetValue(path, out var answer))
            return answer;
        if (Loading)
            return Error(503, "Loading model", "unavailable_error");
        if (RequireKey && path != "/health")
            return Error(401, "Invalid API Key", "authentication_error");

        return path switch
        {
            "/health" => (200, """{"status":"ok"}"""),
            "/v1/models" => (200, ModelsJson()),
            "/slots" when SlotsDisabled => Error(501,
                "This server does not support slots endpoint. Start it with `--slots`", "not_supported_error"),
            "/slots" => (200, SlotsJson()),
            _ => Error(404, "File Not Found", "not_found_error")
        };
    }

    private string ModelsJson()
    {
        return JsonSerializer.Serialize(new
        {
            models = new[] { new { name = ModelId, model = ModelId, type = "model", capabilities = new[] { "completion" } } },
            @object = "list",
            data = new[]
            {
                new
                {
                    id = ModelId,
                    aliases = Aliases,
                    tags = Array.Empty<string>(),
                    @object = "model",
                    created = 1796409391,
                    owned_by = "llamacpp",
                    meta = new
                    {
                        vocab_type = 2,
                        n_vocab = 128000,
                        n_ctx = ContextSize,
                        n_ctx_train = TrainContextSize,
                        n_params = 1728801600L,
                        size = 1837991168L,
                        ftype = "Q8_0"
                    }
                }
            }
        });
    }

    private string SlotsJson()
    {
        return JsonSerializer.Serialize(Enumerable.Range(0, TotalSlots).Select(id => new
        {
            id,
            n_ctx = ContextSize,
            speculative = false,
            is_processing = id < BusySlots
        }));
    }

    private static (int Status, string Body) Error(int status, string message, string type)
    {
        return (status, JsonSerializer.Serialize(new { error = new { code = status, message, type } }));
    }

    private readonly HttpListener _listener;
    private readonly Task _serveLoop;
    private readonly ConcurrentDictionary<string, (int Status, string Body)> _overrides = new();
    private readonly ConcurrentDictionary<string, int> _calls = new();
}
