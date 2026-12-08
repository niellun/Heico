using Heico.Core.Protocol.Messages;

namespace Heico.Core.Protocol;

public enum MessageType : byte
{
    // Simple Messages
    [Payload(typeof(Message))] Heartbeat = 1,    
    [Payload(typeof(Message))] Error = 2,
    [Payload(typeof(PayloadMessage))] AcceptInit = 11,
    [Payload(typeof(PayloadMessage))] AcceptProof = 12,        
    
    // Packed Messages 
    [Payload(typeof(ClientInit))] ClientInit = 129,
    [Payload(typeof(ProofChallange))] ClientProof = 130,

}