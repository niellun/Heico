namespace Heico.Tests.Logging;

// Log is a static singleton that writes to the process-wide console. Tests that
// capture console output would see each other's lines if they ran side by side,
// so this collection is excluded from xUnit's parallel execution.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleCollection
{
    public const string Name = "Console";
}
