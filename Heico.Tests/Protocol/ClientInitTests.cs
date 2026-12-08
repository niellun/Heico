using Heico.Client;
using Heico.Core.Protocol;
using Heico.Core.Protocol.Messages;

namespace Heico.Tests.Protocol;

public sealed class ClientInitTests
{
    private readonly ClientConfig _config = TestConfig.Client(0);

    [Fact]
    public void InfoConstructor_TakesSharedValuesFromTheConfigurationAndTheRestFromItsParameters()
    {
        var id = Guid.NewGuid();

        var info = new ClientInfo(_config, "studio", "mac-m2", id);

        Assert.Equal(_config.Version.Major, info.VersionMajor);
        Assert.Equal(_config.Version.Minor, info.VersionMinor);
        Assert.Equal("studio", info.Name);
        Assert.Equal("mac-m2", info.Type);
        Assert.Equal(_config.MachineId, info.Machine);
        Assert.Equal(id, info.Id);
    }

    [Fact]
    public void Constructor_AddsProtocolAndCodeFromTheConfigurationToTheInfo()
    {
        var info = new ClientInfo(_config, "studio", "mac-m2", Guid.NewGuid());

        var init = new ClientInit(_config.Protocol, info, _config.AuthorisationCode);

        Assert.Same(info, init.Client);
        Assert.Equal(_config.Protocol, init.Protocol);
        Assert.Equal(_config.AuthorisationCode, init.Code);
    }

    [Fact]
    public void ToString_ShowsEveryValueInOneLine()
    {
        var init = new ClientInit
        {
            Extension = ((uint)ClientInit.Magic << 16) | 2,
            Client = new ClientInfo
            {
                VersionMajor = 1,
                VersionMinor = 5,
                Name = "studio",
                Type = "mac-m2",
                Machine = "ABC123",
                Id = Guid.Parse("11111111-2222-3333-4444-555555555555")
            },
            Code = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray()
        };

        // Machine id and client id cut to 8 characters; of the 32-byte code
        // only the first and last 4 bytes, as hex.
        Assert.Equal("v2 studio (mac-m2) v1.5 ABC123 id:11111111... code:01020304..1D1E1F20", init.ToString());
    }

    [Fact]
    public void ToString_LongMachineId_IsCutTo8Characters()
    {
        var info = new ClientInfo { Machine = "0827E206-FFC9-58F6-A643-4EA5B575BA30" };

        Assert.Contains(" 0827E206... id:", info.ToString());
    }

    [Fact]
    public void ToString_ShortCode_IsShownWhole()
    {
        var init = new ClientInit { Code = [0xAB, 0xCD] };

        Assert.EndsWith(" code:ABCD", init.ToString());
    }

    [Fact]
    public void ToString_MissingCodeAndText_DoNotThrow()
    {
        // A message from a client that is not verified yet may lack anything.
        var init = new ClientInit { Client = new ClientInfo { Name = null!, Type = null!, Machine = null! }, Code = null! };

        Assert.EndsWith(" code:<null>", init.ToString());
    }

    [Fact]
    public void EmptyConstructor_FillsInNothing()
    {
        // Used when a received message is read: it must not look anything up.
        var init = new ClientInit();

        Assert.Equal(0, init.Protocol);
        Assert.Empty(init.Code);
        Assert.NotNull(init.Client);
    }

    [Fact]
    public void EmptyInfoConstructor_FillsInNothing()
    {
        var info = new ClientInfo();

        Assert.Equal(0, info.VersionMajor);
        Assert.Equal(0, info.VersionMinor);
        Assert.Equal(Guid.Empty, info.Id);
        Assert.Empty(info.Name);
        Assert.Empty(info.Type);
        Assert.Empty(info.Machine);
    }

    [Fact]
    public async Task ReceivedMessage_HasWhatTheClientSent()
    {
        var sent = new ClientInit(_config.Protocol, new ClientInfo(_config, _config.ClientName, _config.ClientType, Guid.NewGuid()), _config.AuthorisationCode);

        var received = await TestConnection.RoundTripAsync<ClientInit>(sent);

        Assert.Equal(sent.Protocol, received.Protocol);
        Assert.Equal(sent.Client.VersionMajor, received.Client.VersionMajor);
        Assert.Equal(sent.Client.VersionMinor, received.Client.VersionMinor);
        Assert.Equal(sent.Client.Name, received.Client.Name);
        Assert.Equal(sent.Client.Type, received.Client.Type);
        Assert.Equal(sent.Client.Machine, received.Client.Machine);
        Assert.Equal(sent.Client.Id, received.Client.Id);
        Assert.Equal(sent.Code, received.Code);
    }
}
