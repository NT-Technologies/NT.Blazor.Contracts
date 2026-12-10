namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     The general payload. Scenario servers put what they received in <see cref="Name" />.
/// </summary>
public record ItemDto(int Id, string Name);