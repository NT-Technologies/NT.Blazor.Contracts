using Microsoft.AspNetCore.Components.Forms;

namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     The antiforgery token a Blazor Web App renders into the page, which its WebAssembly client reads at startup.
/// </summary>
public sealed class FixedAntiforgeryStateProvider(AntiforgeryRequestToken? _token) : AntiforgeryStateProvider {
    public override AntiforgeryRequestToken? GetAntiforgeryToken() => _token;
}