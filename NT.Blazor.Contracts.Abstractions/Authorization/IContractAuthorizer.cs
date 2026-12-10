namespace NT.Blazor.Contracts;

/// <summary>
///     Checks the current user against a <typeparamref name="TContract" /> method's authorization rules.
/// </summary>
public interface IContractAuthorizer<TContract> {

    /// <param name="metadata">The method's generated attribute instances: interface-level first, then method-level.</param>
    Task<ContractAccess> AuthorizeAsync(IReadOnlyList<object> metadata);
}