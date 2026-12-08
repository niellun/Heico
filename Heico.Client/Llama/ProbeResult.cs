using Heico.Core.Protocol.Messages;

namespace Heico.Client.Llama;

public sealed class ProbeResult
{
    public ProbeResult(ProbeState state, string reason)
    {
        State = state;
        Reason = reason;
    }

    public ProbeResult(ModelInfo model, int totalSlots, int busySlots)
    {
        State = ProbeState.Ready;
        Reason = string.Empty;
        Model = model;
        TotalSlots = totalSlots;
        BusySlots = busySlots;
    }

    public ProbeState State { get; }

    public string Reason { get; }

    public ModelInfo? Model { get; }

    public int TotalSlots { get; }

    public int BusySlots { get; }

    public override string ToString()
    {
        return State == ProbeState.Ready
            ? $"{State} {Model} slots {BusySlots}/{TotalSlots} busy"
            : $"{State} {Reason}";
    }
}
