namespace OutlookMcp.IntegrationTests;

/// <summary>Process tests start and kill real managers; they must not overlap.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProcessTests
{
    public const string Name = "Process";
}
