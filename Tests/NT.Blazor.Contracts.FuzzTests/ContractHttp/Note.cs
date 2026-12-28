namespace NT.Blazor.Contracts.FuzzTests.ContractHttp;

internal sealed record Note(int Id, string? Text, Note[]? Replies);