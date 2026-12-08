namespace Heico.Client.Llama;

public interface ILlamaListener
{
    void StateChange(LlamaManager llama, LlamaState previous);

    void SlotChange(LlamaManager llama);
}
