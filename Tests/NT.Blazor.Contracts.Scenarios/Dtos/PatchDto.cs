namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     The target of a JSON Patch document: settable scalars and a collection.
/// </summary>
public class PatchDto {
    public bool Enabled { get; set; }

    public IEnumerable<string>? Tags { get; set; }

    public string? Text { get; set; }
}