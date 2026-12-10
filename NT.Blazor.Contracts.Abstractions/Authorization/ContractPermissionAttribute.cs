namespace NT.Blazor.Contracts;

/// <summary>
///     Marks a generated <c>CanXAsync()</c> check with the contract method it checks, so tools such as the Razor analyzer can recognize it as a guard by symbol rather than by name.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ContractPermissionAttribute(Type contract, string method) : Attribute {
    public Type Contract { get; } = contract;

    public string Method { get; } = method;
}