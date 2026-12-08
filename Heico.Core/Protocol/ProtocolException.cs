namespace Heico.Core.Protocol;

public sealed class ProtocolException : Exception
{
    public readonly ErrorCode Code;

    public ProtocolException(ErrorCode code) : base(code.GetDescription())
    {
        Code = code;
    }
}
