using System.ComponentModel;
using System.Security.Claims;

namespace NT.Blazor.Contracts;

/// <summary>
///     The scoped <see cref="IContractUser" /> the server's <c>AddNTContracts()</c> registers. <c>MapNTContracts()</c> sets it from the request's user; on other calls,
///     <see cref="ContractAuthorizer{TContract}" /> sets it from <c>AuthenticationStateProvider</c>.
/// </summary>
public sealed class ContractUser : IContractUser {

    public ClaimsPrincipal User { get; private set; } = new(new ClaimsIdentity());

    /// <summary>
    ///     Whether an HTTP request set the user. In-process contract calls in that request then use it, rather than <c>AuthenticationStateProvider</c>, which throws outside a Blazor render.
    /// </summary>
    internal bool IsFromRequest { get; private set; }

    /// <summary>
    ///     Sets the user from the HTTP request. The generated endpoints and <c>UseNTContractUser()</c> call it.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void SetFromRequest(ClaimsPrincipal user) {
        ArgumentNullException.ThrowIfNull(user);
        User = user;
        IsFromRequest = true;
    }

    internal void Set(ClaimsPrincipal user) => User = user;
}