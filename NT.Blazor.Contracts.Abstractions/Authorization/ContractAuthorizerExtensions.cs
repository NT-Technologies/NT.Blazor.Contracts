namespace NT.Blazor.Contracts;

public static class ContractAuthorizerExtensions {

    /// <summary>
    ///     The exception for a denied call. Generated decorators also pass it to failure factories that take an exception.
    /// </summary>
    public static UnauthorizedAccessException CreateException(ContractAccess access) =>
        new(access == ContractAccess.Forbidden
            ? "The current user is not authorized to perform this operation."
            : "Authentication is required to perform this operation.");

    /// <summary>
    ///     Throws <see cref="UnauthorizedAccessException" /> unless the current user may call the method.
    /// </summary>
    public static async Task EnsureAuthorizedAsync<TContract>(this IContractAuthorizer<TContract> authorizer, IReadOnlyList<object> metadata) {
        var access = await authorizer.AuthorizeAsync(metadata).ConfigureAwait(false);
        if (access != ContractAccess.Allowed) {
            throw CreateException(access);
        }
    }
}