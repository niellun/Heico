using Heico.Core;
using Heico.Core.Logging;

namespace Heico.Client;

public sealed class ClientConfig : Configuration
{
    public ClientConfig(string configFile) : base(configFile)
    {
        ClientName = Get("Client:Name", Environment.MachineName);
        ClientType = Get("Client:Type", "Default");
        _clientId = GetClientId();

        HandshakeTimeout = Get("Server:HandshakeTimeout", TimeSpan.FromSeconds(10));
        HeartbeatInterval = Get("Server:HeartbeatInterval", TimeSpan.FromSeconds(5));
        ReconnectMinDelay = Get("Server:ReconnectMinDelay", TimeSpan.FromSeconds(1));
        ReconnectMaxDelay = Get("Server:ReconnectMaxDelay", TimeSpan.FromSeconds(60));

        LlamaUrl = Get("Llama:BaseUrl", "http://127.0.0.1:8080");
        LlamaPollInterval = Get("Llama:PollInterval", TimeSpan.FromSeconds(1));
        LlamaTimeout = Get("Llama:Timeout", TimeSpan.FromSeconds(2));
    }

    public string ClientName { get; }

    public string ClientType { get; }

    public Guid ClientId
    {
        get => _clientId;
        set
        {
            SetClientId(value);
            _clientId = value;
        }
    }

    public TimeSpan HandshakeTimeout { get; }

    public TimeSpan HeartbeatInterval { get; }

    public TimeSpan ReconnectMinDelay { get; }

    public TimeSpan ReconnectMaxDelay { get; }

    public string LlamaUrl { get; }

    public TimeSpan LlamaPollInterval { get; }

    public TimeSpan LlamaTimeout { get; }

    public Guid GetClientId()
    {
        try
        {
            return Guid.Parse(File.ReadAllText(IdPath).Trim());
        }
        catch (FileNotFoundException)
        {
        }
        catch (Exception e)
        {
            Log.Warn("Can't read client id from {0} > {1}", IdPath, e.Message);
        }

        return Guid.Empty;
    }

    public void SetClientId(Guid id)
    {
        try
        {
            File.WriteAllText(IdPath, id.ToString());
        }
        catch (Exception e)
        {
            Log.Warn("Can't save client id to {0} > {1}", IdPath, e.Message);
        }
    }

    private static readonly string IdPath = Path.Combine(AppContext.BaseDirectory, "client.id");

    private Guid _clientId;
}
