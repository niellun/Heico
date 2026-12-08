namespace Heico.Core.Protocol;

[AttributeUsage(AttributeTargets.Field)]
public sealed class PayloadAttribute : Attribute
{
    public PayloadAttribute(Type type)
    {
        Type = type;
    }

    public Type Type { get; }
}
