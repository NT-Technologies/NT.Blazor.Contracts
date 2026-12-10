namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     A query object without BindAsync, bound with [AsParameters]: settable simple values and an array. The computed property is not sent.
/// </summary>
public class SearchQuery {
    public int[]? Ids { get; set; }

    public int Page { get; set; }

    public string? Text { get; set; }

    public string Summary => $"{Text} on page {Page}";
}