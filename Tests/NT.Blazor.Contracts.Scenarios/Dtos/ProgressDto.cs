namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     One server-sent event of an upload's progress.
/// </summary>
public record ProgressDto(int Index, string? FileName, long Bytes);