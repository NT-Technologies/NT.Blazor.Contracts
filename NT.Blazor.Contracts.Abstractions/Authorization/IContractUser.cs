using System.Security.Claims;

namespace NT.Blazor.Contracts;

/// <summary>
///     The user calling a contract on the server, on every path: an HTTP endpoint, prerendering and an interactive server circuit. Inject it into a <c>[GenerateEndpoints]</c> class to
///     scope data to the caller once authorization has let the call through.
/// </summary>
/// <remarks>
///     Read <see cref="User" /> inside each method, not in the constructor: it's set just before each call, after the class is created, and in a circuit it follows the
///     current authentication state.
/// </remarks>
public interface IContractUser {

    /// <summary>
    ///     The caller, or an anonymous user (never null) when no contract call has set it in this scope.
    /// </summary>
    ClaimsPrincipal User { get; }
}