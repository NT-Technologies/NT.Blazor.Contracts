namespace NT.Blazor.Contracts;

/// <summary>
///     The outcome of checking a contract method's authorization rules for the current user.
/// </summary>
public enum ContractAccess {
    Allowed,

    /// <summary>
    ///     The user isn't signed in (HTTP 401).
    /// </summary>
    Unauthenticated,

    /// <summary>
    ///     The user is signed in but doesn't meet the rules (HTTP 403).
    /// </summary>
    Forbidden,
}