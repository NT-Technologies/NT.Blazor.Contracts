using System.Collections;
using System.Globalization;

namespace NT.Blazor.Contracts.Scenarios.Infrastructure;

/// <summary>
///     What a scenario server received, as text the tests compare: values joined by "|", collections in brackets, null as "null".
/// </summary>
public static class Echo {

    public static string Of(params object?[] values) => string.Join("|", values.Select(Text));

    private static string Text(object? value) => value switch {
        null => "null",
        string text => text,
        DateOnly date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable items => "[" + string.Join(",", items.Cast<object?>().Select(Text)) + "]",
        _ => value.ToString() ?? "",
    };
}