using Heico.Client.Core;
using Heico.Client.Llama;
using Heico.Core.Logging;

namespace Heico.Client;

public sealed class Router : ILlamaListener
{
    public Router(Agent agent, LlamaManager llama)
    {
        _agent = agent;
        _llama = llama;
        _llama.Start(this);
    }

    public void StateChange(LlamaManager llama, LlamaState previous)
    {
        var detail = llama.State == LlamaState.Ready ? llama.Model!.ToString() : llama.Reason;
        if (llama.State is LlamaState.Ready or LlamaState.Loading)
            Log.Info("Llama {0} {1} > {2} > {3}", llama.Url, previous, llama.State, detail);
        else
            Log.Warn("Llama {0} {1} > {2} > {3}", llama.Url, previous, llama.State, detail);
    }

    public void SlotChange(LlamaManager llama)
    {
        Log.Debug("Llama {0} slots {1}/{2} busy", llama.Url, llama.BusySlots, llama.TotalSlots);
    }

    private readonly Agent _agent;
    private readonly LlamaManager _llama;
}
