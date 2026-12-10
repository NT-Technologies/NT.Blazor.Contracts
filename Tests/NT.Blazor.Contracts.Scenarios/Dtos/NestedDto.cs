namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     Nested JSON: a collection, a dictionary keyed by int holding collections, and a computed property.
/// </summary>
public record NestedDto(string Id, string Name) {
    public IDictionary<int, IEnumerable<ItemDto>>? Groups { get; init; }

    public IEnumerable<int>? Numbers { get; init; }

    public string DisplayName => $"{Name} ({Id})";
}