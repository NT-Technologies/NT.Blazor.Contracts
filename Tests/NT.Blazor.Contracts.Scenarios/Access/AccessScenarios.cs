using NT.Blazor.Contracts.Scenarios.Contracts;
using NT.Blazor.Contracts.Scenarios.Dtos;
using NT.Blazor.Contracts.Scenarios.Infrastructure;
using NTResult;
using NTR = NTResult.NTResult;

namespace NT.Blazor.Contracts.Scenarios.Access;

/// <summary>
///     Answers once authorization lets the call through; the anonymous method records what it received in <see cref="ScenarioLog" />, and GetCallerAsync answers with the caller's name.
/// </summary>
[GenerateEndpoints]
public class AccessScenarios(ScenarioLog _log, IContractUser _user) : IAccessScenarios {

    public Task<INTResult<ItemDto>> GetAdminAsync(CancellationToken cancellationToken = default) => Task.FromResult(NTR.Success(new ItemDto(1, "admin")));

    public Task<string> GetCallerAsync(CancellationToken cancellationToken = default) => Task.FromResult(_user.User.Identity?.Name ?? "anonymous");

    public Task<string> GetReadAsync(CancellationToken cancellationToken = default) => Task.FromResult("read");

    public Task<string> GetWriteAsync(CancellationToken cancellationToken = default) => Task.FromResult("write");

    public Task<INTResult<int>> PostAnonymousAsync(int id, string? token = null, string? captcha = null, CancellationToken cancellationToken = default) {
        _log.Record(id, Echo.Of(token, captcha));
        return Task.FromResult(NTR.Success(id));
    }
}