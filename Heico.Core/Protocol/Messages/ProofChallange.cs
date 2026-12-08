using MessagePack;

namespace Heico.Core.Protocol.Messages;

[MessagePackObject]
public sealed class ProofChallange : PackMesssage
{
    [SerializationConstructor]
    public ProofChallange() : base(MessageType.ClientProof)
    {
    }

    public ProofChallange(int proofSize, int challengeSize) : base(MessageType.ClientProof)
    {
        Proof = new byte[proofSize];
        Challenge = new byte[challengeSize];
    }

    public ProofChallange(byte[] proof, byte[] challenge) : base(MessageType.ClientProof)
    {
        Proof = proof;
        Challenge = challenge;
    }

    [Key(1)] public byte[] Proof { get; set; } = [];

    [Key(2)] public byte[] Challenge { get; set; } = [];
}
