using System.Net;
using System.Text.Json;
using Heico.Core.Common;
using Heico.Core.Logging;
using Heico.Core.Protocol.Messages;

namespace Heico.Client.Llama;

public sealed class LlamaManager : IDisposable
{
    private const int MaxResponseBytes = 1024 * 1024;

    private const int FailuresBeforeGone = 3;

    public LlamaManager(Uri url, TimeSpan pollInterval, TimeSpan timeout)
    {
        if (pollInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(pollInterval), "Poll interval must be greater than zero");
        if (timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout), "Timeout must be greater than zero");

        Url = url;
        _pollInterval = pollInterval;
        _timeout = timeout;
        _reason = string.Empty;
        _http = new HttpClient(new SocketsHttpHandler { UseProxy = false })
        {
            BaseAddress = url,
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = MaxResponseBytes
        };
        _source = new CancellationTokenSource();
        _token = _source.Token;
        _pollLoop = Task.CompletedTask;
    }

    public Uri Url { get; }

    public LlamaState State => _state;

    public string Reason => _reason;

    public ModelInfo? Model => _model;

    public int TotalSlots => _totalSlots;

    public int BusySlots => _busySlots;

    public void Start(ILlamaListener listener)
    {
        ObjectDisposedException.ThrowIf(_source.IsCancellationRequested, this);
        if (Interlocked.CompareExchange(ref _listener, listener, null) != null)
            throw new InvalidOperationException("Llama manager is already started");

        _pollLoop = Task.Run(PollLoopAsync);
    }

    public void Dispose()
    {
        if (_source.IsCancellationRequested)
            return;

        _source.Cancel();
        _pollLoop.Wait();
        _source.Dispose();
        _http.Dispose();
    }

    private async Task PollLoopAsync()
    {
        try
        {
            while (true)
            {
                var result = await ProbeAsync(_token);
                try
                {
                    Update(result);
                }
                catch (Exception e)
                {
                    Log.Error("{0} update failed > {1}", Url, e.Message);
                    Fail(e.Message);
                }

                await Task.Delay(_pollInterval, _token);
            }
        }
        catch (OperationCanceledException) when (_token.IsCancellationRequested)
        {
        }
    }

    private void Update(ProbeResult result)
    {
        switch (result.State)
        {
            case ProbeState.Failed:
                Fail(result.Reason);
                return;
            case ProbeState.Ready when _state == LlamaState.Ready && result.Model!.Id != _model!.Id:
                SetState(LlamaState.Gone, $"Model changed to {result.Model.Id}");
                break;
            case ProbeState.Ready:
                SetReady(result);
                break;
            case ProbeState.Loading:
                SetState(LlamaState.Loading, result.Reason);
                break;
            case ProbeState.Unsupported:
                SetState(LlamaState.Unsupported, result.Reason);
                break;
            default:
                SetState(LlamaState.Gone, result.Reason);
                break;
        }

        _failures = 0;
    }

    private void Fail(string reason)
    {
        if (++_failures >= FailuresBeforeGone)
            SetState(LlamaState.Gone, reason);
    }

    private void SetReady(ProbeResult result)
    {
        if (_state != LlamaState.Ready)
        {
            var previous = _state;
            _model = result.Model;
            _reason = string.Empty;
            _state = LlamaState.Ready;
            Notify(listener => listener.StateChange(this, previous));
        }

        SetSlots(result.TotalSlots, result.BusySlots);
    }

    private void SetState(LlamaState state, string reason)
    {
        if (state == _state)
            return;

        var previous = _state;
        _reason = reason;
        _state = state;
        if (previous == LlamaState.Ready)
            SetSlots(0, 0);
        Notify(listener => listener.StateChange(this, previous));
    }

    private void SetSlots(int total, int busy)
    {
        if (total == _totalSlots && busy == _busySlots)
            return;

        _totalSlots = total;
        _busySlots = busy;
        Notify(listener => listener.SlotChange(this));
    }

    private void Notify(Action<ILlamaListener> callback)
    {
        try
        {
            callback(_listener!);
        }
        catch (Exception e)
        {
            Log.Error("{0} listener failed > {1}", Url, e.Message);
        }
    }

    private async Task<ProbeResult> ProbeAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(_timeout);

        ProbeResult result;
        try
        {
            result = await ReadAsync(deadline.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            result = new ProbeResult(ProbeState.Failed, "Time out");
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConnectionError)
        {
            result = new ProbeResult(ProbeState.Unreachable, e.Message);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            result = new ProbeResult(ProbeState.Failed, e.Message);
        }

        Log.Verbose("{0} > {1}", Url, result);
        return result;
    }

    private async Task<ProbeResult> ReadAsync(CancellationToken token)
    {
        var (status, models) = await GetAsync("v1/models", token);
        if (status != HttpStatusCode.OK)
            return Failure(status, models);

        var data = models.Property("data");
        var first = data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0 ? data[0] : default;
        var model = new ModelInfo(first);
        if (model.Id.Length == 0)
            return new ProbeResult(ProbeState.Failed, "No model reported");

        (status, var slots) = await GetAsync("slots", token);
        if (status != HttpStatusCode.OK)
            return Failure(status, slots);
        if (slots.ValueKind != JsonValueKind.Array)
            return new ProbeResult(ProbeState.Failed, "Unexpected slots response");

        var busy = slots.EnumerateArray().Count(slot => slot.Property("is_processing").ValueKind == JsonValueKind.True);
        return new ProbeResult(model, slots.GetArrayLength(), busy);
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> GetAsync(string path, CancellationToken token)
    {
        using var response = await _http.GetAsync(path, token);
        var bytes = await response.Content.ReadAsByteArrayAsync(token);
        try
        {
            using var document = JsonDocument.Parse(bytes);
            return (response.StatusCode, document.RootElement.Clone());
        }
        catch (JsonException) when (response.StatusCode != HttpStatusCode.OK)
        {
            return (response.StatusCode, default);
        }
    }

    private static ProbeResult Failure(HttpStatusCode status, JsonElement body)
    {
        var message = body.Property("error").ReadString("message");
        var reason = message.Length > 0 ? $"HTTP {(int)status} {message}" : $"HTTP {(int)status}";
        var state = status switch
        {
            HttpStatusCode.ServiceUnavailable => ProbeState.Loading,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotImplemented => ProbeState.Unsupported,
            _ => ProbeState.Failed
        };
        return new ProbeResult(state, reason);
    }

    private readonly TimeSpan _pollInterval;
    private readonly TimeSpan _timeout;
    private readonly HttpClient _http;
    private readonly CancellationTokenSource _source;
    private readonly CancellationToken _token;
    private ILlamaListener? _listener;
    private Task _pollLoop;
    private volatile LlamaState _state;
    private volatile string _reason;
    private volatile ModelInfo? _model;
    private volatile int _totalSlots;
    private volatile int _busySlots;
    private int _failures;
}
