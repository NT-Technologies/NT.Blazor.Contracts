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
    private const string _ntApiVersionAttribute = "NT.Blazor.Contracts.NTApiVersionAttribute";

    // yyyy-MM-dd, major[.minor], or both with a dot between, then [-status], e.g. "2.0", "1", "2023-01-01", "2.0-beta.1": exactly what Asp.Versioning's own parser accepts
    private static readonly Regex _format = new(
        @"^(?:(?<group>[0-9]{4}-[0-9]{2}-[0-9]{2})(?:\.(?<major>[0-9]+)(?:\.(?<minor>[0-9]+))?)?|(?<major>[0-9]+)(?:\.(?<minor>[0-9]+))?)(?:-(?<status>\p{L}(?:[\p{L}\p{Nd}.]*[\p{L}\p{Nd}])?))?\z");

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

    /// <summary>
    ///     The versions on the contract and its methods that Asp.Versioning rejects: the attribute, what it's on and its version.
    /// </summary>
    public static IEnumerable<(AttributeData Attribute, string Target, string Version)> Invalid(INamedTypeSymbol contract) =>
        Declared(contract).Select(a => (Attribute: a, Target: contract.Name))
            .Concat(ContractMethods(contract).SelectMany(m => MappedTo(m).Concat(Declared(m)).Select(a => (Attribute: a, Target: $"{m.ContainingType.Name}.{m.Name}"))))
            // An attribute class of your own can take anything, so only Asp.Versioning's and [NTApiVersion] are known to hold a version
            .Where(v => v.Attribute.AttributeClass?.ToDisplayString() is _ntApiVersionAttribute or _apiVersionAttribute or _mapToApiVersionAttribute)
            .Where(v => Text(v.Attribute) is not null && Parse(v.Attribute) is null)
            .Select(v => (v.Attribute, v.Target, Text(v.Attribute)!));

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
    ///     The version, or null when it isn't one.
    /// </summary>
    private static Version? Parse(AttributeData attribute) {
        if (Text(attribute) is not { } text || _format.Match(text) is not { Success: true } match) {
            return null;
        }

        var (group, major, minor, status) = (match.Groups["group"], match.Groups["major"], match.Groups["minor"], match.Groups["status"]);
        var version = new Version { Text = text, Status = status.Success ? status.Value : null };
        if (group.Success) {
            if (!DateTime.TryParseExact(group.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) {
                return null;
            }

            version.Group = date;
        }

        // The digits can still be too many for an int; without a minor, "2" is 2.0
        return (!major.Success || int.TryParse(major.Value, NumberStyles.None, CultureInfo.InvariantCulture, out version.Major))
            && (!minor.Success || int.TryParse(minor.Value, NumberStyles.None, CultureInfo.InvariantCulture, out version.Minor)) ? version : null;
    }

    /// <summary>
    ///     The version as text, from the three constructor shapes: (string), (double, status), (year, month, day, status). Null for any other.
    /// </summary>
    private static string? Text(AttributeData attribute) {
        var args = attribute.ConstructorArguments.Select(a => a.Kind == TypedConstantKind.Array ? null : a.Value).ToList();
        string WithStatus(string version, int index) => args.Count > index && args[index] is string { Length: > 0 } status ? version + "-" + status : version;
        return (args.Count > 0 ? args[0] : null) switch {
            string text => text,
            double number => WithStatus(number.ToString("0.0##########", CultureInfo.InvariantCulture), 1),
            int year when args.Count >= 3 && args[1] is int month && args[2] is int day => WithStatus(string.Format(CultureInfo.InvariantCulture, "{0:0000}-{1:00}-{2:00}", year, month, day), 3),
            _ => null,
        };
    }

    private sealed class Version {
        public DateTime? Group;
        public int Major = -1;
        public int Minor;
        public string? Status;
        public string Text = "";
    }
}