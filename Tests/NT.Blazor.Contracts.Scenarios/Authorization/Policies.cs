namespace NT.Blazor.Contracts.Scenarios.Authorization;

/// <summary>
///     Policy and role names. The test host registers each policy as "has the role of the same name".
/// </summary>
public static class Policies {
    public const string Admin = nameof(Admin);
    public const string CanRead = nameof(CanRead);
    public const string CanWrite = nameof(CanWrite);
    public const string Operator = nameof(Operator);

    /// <summary>Machine clients: PeopleOnly rejects them whatever else they hold.</summary>
    public const string ServiceAccount = "service-account";
}