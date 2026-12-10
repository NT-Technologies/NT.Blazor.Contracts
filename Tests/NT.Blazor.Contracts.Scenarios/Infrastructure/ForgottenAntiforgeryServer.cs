namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     The same server as an app that registers antiforgery services (AddRazorComponents does) but never calls UseAntiforgery().
/// </summary>
public sealed class ForgottenAntiforgeryServer : ScenarioServer {
    protected override bool CallsUseAntiforgery => false;
}