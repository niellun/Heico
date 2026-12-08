using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Heico.Core;

namespace Heico.Server;

public sealed class ServerConfig : Configuration
{
    public ServerConfig(string configFile, X509Certificate2 cert) : base(configFile)
    {
        MaxAgents = Get("Server:MaxAgents", 100);
        MaxPending = Get("Server:MaxPending", 100);
        InitTimeout = Get("Server:InitTimeout", TimeSpan.FromSeconds(2));
        HandshakeTimeout = Get("Server:HandshakeTimeout", TimeSpan.FromSeconds(10));
        HeartbeatInterval = Get("Server:HeartbeatInterval", TimeSpan.FromSeconds(5));
        TlsOptions = new SslServerAuthenticationOptions
        {
            ServerCertificateContext = SslStreamCertificateContext.Create(cert, null, offline: true)
        };
        CertHash = SHA256.HashData(cert.GetRawCertData());
    }

    public byte[] CertHash { get; }

    // Connections still in the handshake (not verified yet) held at the same
    // time. Every connection over this is refused at once.
    public int MaxPending { get; }

    // Verified agents connected at the same time.
    public int MaxAgents { get; }

    // Time a new connection has to send the header of its Hello; it is
    // refused if nothing (or not enough) has arrived by then.
    public TimeSpan InitTimeout { get; }

    // Time a connection may stay in the handshake; it is closed if it has not
    // been verified by then.
    public TimeSpan HandshakeTimeout { get; }

    public TimeSpan HeartbeatInterval { get; }

    public SslServerAuthenticationOptions TlsOptions { get; }
}