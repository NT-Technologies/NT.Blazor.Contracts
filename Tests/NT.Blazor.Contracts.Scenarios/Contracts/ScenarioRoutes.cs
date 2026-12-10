namespace NT.Blazor.Contracts.Scenarios.Contracts;

/// <summary>
///     Route prefixes kept as constants, the way apps share them between contracts and other code; routes interpolate them.
/// </summary>
public static class ScenarioRoutes {
    public const string Attributes = "/api/v{version:apiVersion}/attributes";
    public const string Binding = "/api/v{version:apiVersion}/binding";
    public const string Responses = "/api/v{version:apiVersion}/responses";
}