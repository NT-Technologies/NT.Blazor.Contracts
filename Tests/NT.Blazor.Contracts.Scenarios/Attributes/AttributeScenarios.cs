using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.FeatureManagement.Mvc;
using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Infrastructure;

namespace NT.Blazor.Contracts.Scenarios.Attributes;

/// <summary>
///     Answers when the attribute lets the call through; <see cref="ScenarioServer" /> registers the rate limit policy and the features.
/// </summary>
[GenerateEndpoints]
public class AttributeScenarios : IAttributeScenarios {

    [FeatureGate(ScenarioServer.DisabledFeature)]
    public Task<string> GetDisabledFeatureAsync(CancellationToken cancellationToken = default) => Task.FromResult("disabled");

    [FeatureGate(ScenarioServer.EnabledFeature)]
    public Task<string> GetEnabledFeatureAsync(CancellationToken cancellationToken = default) => Task.FromResult("enabled");

    [EnableRateLimiting(ScenarioServer.OnePerPath)]
    public Task<Guid> GetLimitedAsync(Guid key, CancellationToken cancellationToken = default) => Task.FromResult(key);

    [RequestSizeLimit(64)]
    public Task<int> PostSizedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(text.Length);
}