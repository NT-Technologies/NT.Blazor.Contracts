using Microsoft.AspNetCore.Authorization;
using NT.Blazor.Contracts.Scenarios.Authorization;
using NT.Blazor.Contracts.Scenarios.Dtos;
using NTResult;

namespace NT.Blazor.Contracts.Scenarios.Contracts;

/// <summary>
///     Who may call what: an interface policy, a method policy stacked on it, roles plus a requirement the attribute carries itself, and an anonymous method. One method answers with
///     the caller's name, as the class sees it through IContractUser.
/// </summary>
[NTAuthorize(Policy = Policies.CanRead), NTApiVersion(1.0)]
public interface IAccessScenarios {

    [NTHttpGet("/api/v{version:apiVersion}/access/read")]
    Task<string> GetReadAsync(CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/access/caller")]
    Task<string> GetCallerAsync(CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/access/write"), NTAuthorize(Policy = Policies.CanWrite)]
    Task<string> GetWriteAsync(CancellationToken cancellationToken = default);

    [NTHttpGet("/api/v{version:apiVersion}/access/admin"), PeopleOnly, NTAuthorize(Roles = Policies.Admin + "," + Policies.Operator)]
    Task<INTResult<ItemDto>> GetAdminAsync(CancellationToken cancellationToken = default);

    [NTHttpPost("/api/v{version:apiVersion}/access/anonymous/{id}"), AllowAnonymous]
    Task<INTResult<int>> PostAnonymousAsync(int id, string? token = null, [NTHeader("X-Captcha")] string? captcha = null, CancellationToken cancellationToken = default);
}