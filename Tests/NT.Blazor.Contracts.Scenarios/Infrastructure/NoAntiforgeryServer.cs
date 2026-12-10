namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     The same server as an app that never calls AddAntiforgery or UseAntiforgery, such as a standalone WebAssembly app's API server. Use <see cref="ScenarioServer.ClientWithoutToken" />: there is no token to send.
/// </summary>
public sealed class NoAntiforgeryServer : ScenarioServer {
    protected override bool UseAntiforgery => false;
}