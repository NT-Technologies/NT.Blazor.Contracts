namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     A [Flags] enum, sent as "A, B".
/// </summary>
[Flags]
public enum StatusFlags {
    None = 0,
    A = 1,
    B = 2,
    C = 4,
}