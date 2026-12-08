using Heico.Client;
using Heico.Core.Logging;
using Heico.Core.Protocol.Messages;
using Heico.Tests.Logging;

namespace Heico.Tests.Identity;

// ClientConfig keeps the client id in client.id next to the program, which
// for tests is the test output directory. Each test starts and ends without
// that file. In the console collection because the tests read what the
// configuration logs, and so that the log tests never see this file half made.
[Collection(ConsoleCollection.Name)]
public sealed class ClientIdTests : IDisposable
{
    private static readonly string IdPath = Path.Combine(AppContext.BaseDirectory, "client.id");

    private readonly ConsoleCapture _console = new();

    public ClientIdTests()
    {
        RemoveIdFile();
    }

    public void Dispose()
    {
        RemoveIdFile();
        _console.Dispose();
    }

    [Fact]
    public void NoFile_GivesAnEmptyIdAndLogsNothing()
    {
        Log.SetLevel(LogLevel.Info);

        var config = TestConfig.Client(0);

        Assert.Equal(Guid.Empty, config.ClientId);
        Assert.Empty(_console.StopLogAndReadEntries());
    }

    [Fact]
    public void SetId_IsReturnedAndStoredAsText()
    {
        var config = TestConfig.Client(0);
        var id = Guid.NewGuid();

        config.ClientId = id;

        Assert.Equal(id, config.ClientId);
        Assert.Equal(id.ToString(), File.ReadAllText(IdPath));
    }

    [Fact]
    public void StoredId_IsReadByTheNextConfiguration()
    {
        var id = Guid.NewGuid();
        TestConfig.Client(0).ClientId = id;

        var next = TestConfig.Client(0);

        Assert.Equal(id, next.ClientId);
        Assert.Equal(id, next.GetClientId());
    }

    [Fact]
    public void IdWrittenByHandWithSpacesAndNewLine_IsRead()
    {
        var id = Guid.NewGuid();
        File.WriteAllText(IdPath, $"  {id}\n");

        Assert.Equal(id, TestConfig.Client(0).ClientId);
    }

    [Fact]
    public void FileWithSomethingElse_GivesAnEmptyIdAndWarns()
    {
        File.WriteAllText(IdPath, "not an id");
        Log.SetLevel(LogLevel.Info);

        var config = TestConfig.Client(0);

        Assert.Equal(Guid.Empty, config.ClientId);
        var entry = Assert.Single(_console.StopLogAndReadEntries());
        Assert.Contains(" W [ClientConfig] Can't read client id from ", entry);
    }

    [Fact]
    public void FileThatCannotBeWritten_WarnsInsteadOfThrowing()
    {
        var config = TestConfig.Client(0);
        Directory.CreateDirectory(IdPath);
        Log.SetLevel(LogLevel.Info);

        config.ClientId = Guid.NewGuid();

        var entry = Assert.Single(_console.StopLogAndReadEntries());
        Assert.Contains(" W [ClientConfig] Can't save client id to ", entry);
    }

    [Fact]
    public void ClientInit_SendsTheStoredId()
    {
        var config = TestConfig.Client(0);
        config.ClientId = Guid.NewGuid();

        var init = new ClientInit(config.Protocol, new ClientInfo(config, config.ClientName, config.ClientType, config.ClientId), config.AuthorisationCode);

        Assert.Equal(config.ClientId, init.Client.Id);
    }

    private static void RemoveIdFile()
    {
        if (Directory.Exists(IdPath))
            Directory.Delete(IdPath);

        File.Delete(IdPath);
    }
}
