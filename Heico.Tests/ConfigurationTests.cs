using System.Net;
using System.Security.Cryptography;
using System.Text;
using Heico.Client;
using Heico.Core.Logging;
using Heico.Server;
using Heico.Tests.Security;

namespace Heico.Tests;

// Reads the appsettings.json of the test project, whose values differ from
// every default, and files written by the tests themselves.
public sealed class ConfigurationTests
{
    private const string File = "appsettings.json";

    [Fact]
    public void SharedSettings_ComeFromTheSettingsFile()
    {
        var config = new ClientConfig(File);

        Assert.Equal(LogLevel.Debug, config.LogLevel);
        Assert.Equal(IPAddress.Loopback, config.ServerAddress);
        Assert.Equal(21998, config.ServerPort);
    }

    [Fact]
    public void AuthorisationCode_IsSha256OfAFixedTextFollowedByTheSecret()
    {
        // Pins the derivation: changing it would make new servers refuse
        // clients of the previous build before TLS.
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes("HeicoClientAuthCode" + "correct horse battery staple"));

        Assert.Equal(expected, new ClientConfig(File).AuthorisationCode);
    }

    [Fact]
    public void TlsCode_IsSha256OfAnotherFixedTextFollowedByTheSecret()
    {
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes("HeicoTlsCode" + "correct horse battery staple"));

        Assert.Equal(expected, new ClientConfig(File).TlsCode);
    }

    [Fact]
    public void AuthorisationCode_IsNotTheKeyUsedInsideTls()
    {
        var config = new ClientConfig(File);

        Assert.NotEqual(config.TlsCode, config.AuthorisationCode);
    }

    [Fact]
    public void MachineId_IsReadOnThisComputer()
    {
        Assert.False(string.IsNullOrWhiteSpace(new ClientConfig(File).MachineId));
    }

    [Fact]
    public void ClientSettings_ComeFromTheSettingsFile()
    {
        var config = new ClientConfig(File);

        Assert.Equal("log-test", config.ClientName);
        Assert.Equal("test-box", config.ClientType);
        Assert.Equal(TimeSpan.FromSeconds(4), config.HandshakeTimeout);
        Assert.Equal(TimeSpan.FromSeconds(3), config.HeartbeatInterval);
        Assert.Equal(TimeSpan.FromSeconds(2), config.ReconnectMinDelay);
        Assert.Equal(TimeSpan.FromSeconds(30), config.ReconnectMaxDelay);
        Assert.Equal("http://127.0.0.1:9999", config.LlamaUrl);
        Assert.Equal(TimeSpan.FromMilliseconds(500), config.LlamaPollInterval);
        Assert.Equal(TimeSpan.FromSeconds(3), config.LlamaTimeout);
    }

    [Fact]
    public void ServerCertHash_IsSha256OfTheCertificate()
    {
        var config = new ServerConfig(File, TestCertificates.Server);

        Assert.Equal(SHA256.HashData(TestCertificates.Server.GetRawCertData()), config.CertHash);
    }

    [Fact]
    public void ServerSettings_ComeFromTheSettingsFile()
    {
        var config = new ServerConfig(File, TestCertificates.Server);

        Assert.Equal(7, config.MaxPending);
        Assert.Equal(8, config.MaxAgents);
        Assert.Equal(TimeSpan.FromSeconds(1), config.InitTimeout);
        Assert.Equal(TimeSpan.FromSeconds(4), config.HandshakeTimeout);
        Assert.Equal(TimeSpan.FromSeconds(3), config.HeartbeatInterval);
        Assert.NotNull(config.TlsOptions.ServerCertificateContext);
    }

    [Fact]
    public void MissingSettingsFile_GivesTheDefaults()
    {
        var client = new ClientConfig("no-such-file.json");
        var server = new ServerConfig("no-such-file.json", TestCertificates.Server);

        Assert.Equal(LogLevel.Info, client.LogLevel);
        Assert.Equal(IPAddress.Any, client.ServerAddress);
        Assert.Equal(9093, client.ServerPort);
        Assert.Equal(Environment.MachineName, client.ClientName);
        Assert.Equal("Default", client.ClientType);
        Assert.Equal(TimeSpan.FromSeconds(1), client.ReconnectMinDelay);
        Assert.Equal(TimeSpan.FromSeconds(60), client.ReconnectMaxDelay);
        Assert.Equal("http://127.0.0.1:8080", client.LlamaUrl);
        Assert.Equal(TimeSpan.FromSeconds(1), client.LlamaPollInterval);
        Assert.Equal(TimeSpan.FromSeconds(2), client.LlamaTimeout);
        Assert.Equal(100, server.MaxPending);
        Assert.Equal(100, server.MaxAgents);
        Assert.Equal(TimeSpan.FromSeconds(10), server.HandshakeTimeout);
        Assert.Equal(TimeSpan.FromSeconds(5), server.HeartbeatInterval);
    }

    [Theory]
    [InlineData("\"not an address\"")]
    [InlineData("\"999.1.1.1\"")]
    public void WrongServerAddress_GivesAnyAddress(string address)
    {
        var config = new ClientConfig(WriteFile($"{{ \"Server\": {{ \"Address\": {address} }} }}"));

        Assert.Equal(IPAddress.Any, config.ServerAddress);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("70000")]
    public void PortOutOfRange_GivesTheDefault(string port)
    {
        var config = new ClientConfig(WriteFile($"{{ \"Server\": {{ \"Port\": {port} }} }}"));

        Assert.Equal(9093, config.ServerPort);
    }

    // Writes a settings file of its own for a test and returns its full path.
    private static string WriteFile(string json)
    {
        var path = Path.Combine(Path.GetTempPath(), "heico-config-" + Guid.NewGuid() + ".json");
        System.IO.File.WriteAllText(path, json);
        return path;
    }
}
