using System.ComponentModel;

namespace Heico.Core.Protocol;

public enum ErrorCode : short
{
    [Description("Unknown error")]
    Unknown = -1,

    [Description("Unexpected or malformed message")]
    ProtocolError = 400,

    [Description("Authorisation code is not valid")]
    InvalidAuthorisationCode = 401,

    [Description("Shared secret verification failed")]
    AuthenticationFailed = 403,

    [Description("First message is not a ClientInit")]
    InvalidInitCode = 405,

    [Description("No ClientInit received in time")]
    InitTimeout = 408,

    [Description("Handshake not completed in time")]
    HandshakeTimeout = 409,

    [Description("No heartbeat received in time")]
    HeartbeatTimeout = 410,

    [Description("ClientInit has no payload")]
    InvalidInitSize = 411,

    [Description("Not a Heico client")]
    InvalidInitMagic = 412,

    [Description("Expected a ClientProof")]
    ProofNotReceived = 413,

    [Description("Client challenge has a wrong size")]
    WrongChallengeSize = 414,

    [Description("Message could not be decoded")]
    DeserialisationError = 422,

    [Description("Protocol version is not supported")]
    ProtocolMissmatch = 426,

    [Description("Unexpected error")]
    UnexpectedError = 500,

    [Description("Server is stopping")]
    ServerStopping = 502,

    [Description("Server has no free handshake slots")]
    ServerBusy = 503,

    [Description("Server has no free agent slots")]
    AgentLimitReached = 507,
    
    [Description("Message type mismatch")]
    InvalidType = 508,
}
