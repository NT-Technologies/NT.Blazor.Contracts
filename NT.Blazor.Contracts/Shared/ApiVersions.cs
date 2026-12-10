using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Reads Asp.Versioning attributes: <c>[NTApiVersion]</c>/ <c>[ApiVersion]</c>, <c>[MapToApiVersion]</c> and anything implementing <c>IApiVersionNeutral</c>. Versions are compared the way
///     Asp.Versioning does, so the client can pick the highest.
/// </summary>
internal static class ApiVersions {
    private const string _apiVersionAttribute = "Asp.Versioning.ApiVersionAttribute";
    private const string _mapToApiVersionAttribute = "Asp.Versioning.MapToApiVersionAttribute";

    // [yyyy-MM-dd][.]major[.minor][-status], e.g. "2.0", "1", "2023-01-01", "2.0-beta"
    private static readonly Regex _format = new(@"^(?:(\d{4}-\d{2}-\d{2})\.?)?(?:(\d+)(?:\.(\d+))?)?(?:-(.+))?$");

    // {version:apiVersion}
    private static readonly Regex _versionPlaceholder = new(@"\{[^}:]+:apiVersion\}");

    /// <summary>
    ///     Sends the version the way Asp.Versioning's default readers accept it: in the URL segment if the route has one, otherwise as ?api-version= (routes have no query string of their own).
    /// </summary>
    public static string Apply(string path, string version) =>
        HasVersionPlaceholder(path) ? _versionPlaceholder.Replace(path, version) : path + "?api-version=" + Uri.EscapeDataString(version);

    /// <summary>
    ///     [ApiVersion] (or [NTApiVersion]) on a symbol.
    /// </summary>
    public static IEnumerable<AttributeData> Declared(ISymbol symbol) => symbol.GetAttributes().Where(a => InheritsFrom(a.AttributeClass, _apiVersionAttribute));

    public static bool HasVersionPlaceholder(string path) => _versionPlaceholder.IsMatch(path);

    /// <summary>
    ///     The version a client call should send: the highest the method maps to (or declares), otherwise the highest the contract declares. Null for version-neutral methods and unversioned contracts.
    /// </summary>
    public static string? Highest(INamedTypeSymbol contract, IMethodSymbol method) {
        if (IsNeutral(contract) || IsNeutral(method)) {
            return null;
        }

        var own = MappedTo(method).Concat(Declared(method)).ToList();
        return (own.Count > 0 ? own : Declared(contract))
            .Select(Parse)
            .OfType<Version>()
            .OrderByDescending(v => v, Comparer<Version>.Create(Compare))
            .FirstOrDefault()?.Text;
    }

    public static bool IsDeprecated(AttributeData attribute) =>
        attribute.NamedArguments.Any(a => a.Key == "Deprecated" && a.Value.Value is true);

    public static bool IsNeutral(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => Implements(a, "Asp.Versioning.IApiVersionNeutral"));

    public static IEnumerable<AttributeData> MappedTo(IMethodSymbol method) => method.GetAttributes().Where(a => InheritsFrom(a.AttributeClass, _mapToApiVersionAttribute));

    /// <summary>
    ///     Group date, then major, then minor; a release (no status) is higher than any pre-release of the same version.
    /// </summary>
    private static int Compare(Version left, Version right) {
        var result = Nullable.Compare(left.Group, right.Group);
        result = result != 0 ? result : left.Major.CompareTo(right.Major);
        result = result != 0 ? result : left.Minor.CompareTo(right.Minor);
        result = result != 0 ? result : (left.Status is null).CompareTo(right.Status is null);
        return result != 0 ? result : string.Compare(left.Status, right.Status, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     The three constructor shapes: (string), (double, status), (year, month, day, status).
    /// </summary>
    private static Version? Parse(AttributeData attribute) {
        var args = attribute.ConstructorArguments.Select(a => a.Value).ToList();
        switch (args.Count > 0 ? args[0] : null) {
            case string text when _format.Match(text) is { Success: true } match:
                return new Version {
                    Group = match.Groups[1].Success ? DateTime.ParseExact(match.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
                    Major = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : -1,
                    Minor = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0, // "2" is 2.0
                    Status = match.Groups[4].Success ? match.Groups[4].Value : null,
                    Text = text,
                };

            case double number:
                var digits = number.ToString("0.0##########", CultureInfo.InvariantCulture).Split('.');
                var status = args.Count > 1 ? args[1] as string : null;
                return new Version {
                    Major = int.Parse(digits[0], CultureInfo.InvariantCulture),
                    Minor = int.Parse(digits[1], CultureInfo.InvariantCulture),
                    Status = status,
                    Text = digits[0] + "." + digits[1] + (status is null ? "" : "-" + status),
                };

            case int year when args.Count >= 3 && args[1] is int month && args[2] is int day:
                var dateStatus = args.Count > 3 ? args[3] as string : null;
                var group = new DateTime(year, month, day);
                return new Version {
                    Group = group,
                    Status = dateStatus,
                    Text = group.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + (dateStatus is null ? "" : "-" + dateStatus),
                };

            default:
                return null;
        }
    }

    private sealed class Version {
        public DateTime? Group;
        public int Major = -1;
        public int Minor;
        public string? Status;
        public string Text = "";
    }
}