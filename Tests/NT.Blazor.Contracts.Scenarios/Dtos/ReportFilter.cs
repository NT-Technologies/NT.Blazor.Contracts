using Microsoft.AspNetCore.Http;

namespace NT.Blazor.Contracts.Scenarios.Dtos;

/// <summary>
///     A query object with init-only and required properties, collections, and a BindAsync that reads repeated or comma-separated keys and rejects requests without the dates.
/// </summary>
public record ReportFilter {
    public required DateOnly EndDate { get; init; }

    public IEnumerable<int>? GroupIds { get; init; } = [];

    public bool IncludeArchived { get; init; }

    public int? OwnerId { get; init; }

    public required DateOnly StartDate { get; init; }

    public IEnumerable<string>? Tags { get; init; } = [];

    public static ValueTask<ReportFilter?> BindAsync(HttpContext context) {
        var query = context.Request.Query;
        if (!DateOnly.TryParse(query[nameof(StartDate)].FirstOrDefault(), out var start) || !DateOnly.TryParse(query[nameof(EndDate)].FirstOrDefault(), out var end)) {
            return ValueTask.FromResult<ReportFilter?>(null);
        }

        return ValueTask.FromResult<ReportFilter?>(new ReportFilter {
            OwnerId = int.TryParse(query[nameof(OwnerId)].FirstOrDefault(), out var ownerId) ? ownerId : null,
            StartDate = start,
            EndDate = end,
            GroupIds = [.. query[nameof(GroupIds)].SelectMany(s => s!.Split(',', StringSplitOptions.RemoveEmptyEntries)).Select(int.Parse)],
            Tags = [.. query[nameof(Tags)].Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!)],
            IncludeArchived = bool.TryParse(query[nameof(IncludeArchived)].FirstOrDefault(), out var archived) && archived,
        });
    }
}