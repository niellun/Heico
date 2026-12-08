using System.Security.Cryptography;
using Heico.Core.Common;
using Heico.Core.Protocol.Messages;

namespace Heico.Core.Protocol;

public static class MessageFactory
{
    public static Message Error(ErrorCode code)
    {
        return new Message(MessageType.Error, (ushort)code);
    }

    public static PayloadMessage AcceptInit(ushort size)
    {
        var result = new PayloadMessage(MessageType.AcceptInit, size);
        RandomNumberGenerator.Fill(result.Payload.Span);
        return result;
    }

    public static PayloadMessage AcceptProof(ushort size, ReadOnlySpan<byte> secret, ReadOnlySpan<byte> cert,
        ReadOnlySpan<byte> challenge)
    {
        var result = new PayloadMessage(MessageType.AcceptProof, size);
        Proof.Compute(result.Payload.Span, secret, cert, challenge);
        return result;
    }

    public static ProofChallange ProofChallange(int challengeSize, int proofSize, ReadOnlySpan<byte> secret,
        ReadOnlySpan<byte> cert, ReadOnlySpan<byte> challenge)
    {
        var result = new ProofChallange(proofSize, challengeSize);
        RandomNumberGenerator.Fill(result.Challenge);
        Proof.Compute(result.Proof, secret, cert, challenge);
        return result;
    }
}