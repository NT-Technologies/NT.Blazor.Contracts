namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     A report whose line type is nested inside it, so generated code must name the element type through its outer class.
/// </summary>
public record SummaryDto(string Title) {

    public record LineDto(int Id, decimal Amount);
}