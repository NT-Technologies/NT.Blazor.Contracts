namespace NT.Blazor.Contracts.Scenarios.Contracts;

/// <summary>
///     Endpoint attributes the implementation carries, as a controller would: a rate limit, feature gates and a request size limit.
/// </summary>
[NTApiVersion(1.0)]
public interface IAttributeScenarios {

    [NTHttpGet($"{ScenarioRoutes.Attributes}/limited/{{key:guid}}")]
    Task<Guid> GetLimitedAsync(Guid key, CancellationToken cancellationToken = default);

    [NTHttpGet($"{ScenarioRoutes.Attributes}/features/enabled")]
    Task<string> GetEnabledFeatureAsync(CancellationToken cancellationToken = default);

    [NTHttpGet($"{ScenarioRoutes.Attributes}/features/disabled")]
    Task<string> GetDisabledFeatureAsync(CancellationToken cancellationToken = default);

    [NTHttpPost($"{ScenarioRoutes.Attributes}/sized")]
    Task<int> PostSizedAsync([NTBody] string text, CancellationToken cancellationToken = default);
}