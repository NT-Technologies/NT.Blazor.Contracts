using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;

namespace NT.Blazor.Contracts.Generator;

internal static class Diagnostics {

    public static readonly DiagnosticDescriptor AmbiguousConverter = new(
        "NTBC0011", "Several converters match",
        "Several registered converters match '{0}' ({1}); implement the method yourself or register fewer converters",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ClientMissingHttpAttribute = new(
        "NTBC0004", "Client method can't be sent over HTTP",
        "'{0}' can't be sent over HTTP ({1}), so the generated client method throws NotSupportedException; change the interface method, or implement the method yourself",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateEndpointName = new(
        "NTBC0007", "Duplicate endpoint name",
        "Endpoint name '{0}' is used by more than one method; add [DisplayName(\"...\")] to the interface method, or [EndpointName(\"...\")] to the implementation, to make it unique",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor EndpointSkipped = new(
        "NTBC0005", "Endpoint not generated",
        "No endpoint generated for '{0}': {1}",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor PrimaryConstructorWithoutHttpClient = new(
        "NTBC0015", "Primary constructor has no HttpClient",
        "'{0}' has a primary constructor without an HttpClient parameter, so the generated transport can't be created; add an HttpClient parameter",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor FilterIgnored = new(
        "NTBC0016", "MVC filter is ignored",
        "[{0}] on '{1}' is an MVC filter, which generated endpoints don't run; apply it with an endpoint filter or a convention instead",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor FileWithoutName = new(
        "NTBC0014", "File has no file name",
        "'{0}': [NTFile] on '{1}' names no FileName, so the file is sent as '{1}'; add a file name parameter and link it with FileName = nameof(...)",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ImplementationAuthorizationIgnored = new(
        "NTBC0008", "Authorization attribute is ignored",
        "[{0}] on '{1}' is ignored; put authorization attributes on the contract interface",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidApiVersion = new(
        "NTBC0019", "API version isn't valid",
        "'{0}' on '{1}' isn't a valid API version; use a number (2.0), a date (2024-06-30) or both (2024-06-30.2.0), with an optional status (2.0-beta)",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor MustBePartial = new(
        "NTBC0001", "Class must be partial",
        "'{0}' must be declared partial to use [GenerateHttpClient]",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NeutralRouteHasVersion = new(
        "NTBC0013", "Version-neutral route has a version segment",
        "'{0}' is API version-neutral, but its route contains an {{...:apiVersion}} segment the client can't fill",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoContract = new(
        "NTBC0003", "Contract interface not found",
        "Could not determine the contract interface for '{0}': {1}",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NotAwaitable = new(
        "NTBC0006", "Method must be asynchronous",
        "'{0}' must return Task, Task<T>, ValueTask or ValueTask<T> so authorization can run before it",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OverloadPermissionsDiffer = new(
        "NTBC0009", "No permission check for overloads with different rules",
        "Overloads of '{0}' have different authorization rules, so no '{1}' check was generated; give the overloads different names",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnguardedCall = new(
        "NTBC0010", "Unguarded call to a method that requires authorization",
        "'{0}' requires authorization, but this call isn't guarded; check '{1}' first, or call it inside <AuthorizeView> or from an [Authorize] page with the same requirements",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UndisposedResponse = new(
        "NTBC0017", "HttpResponseMessage from a contract call isn't disposed",
        "The HttpResponseMessage '{0}' returns isn't disposed; its body streams over the connection until it is, so declare it with 'using' or dispose it",
        _category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor PackageVersionMismatch = new(
        "NTBC0018", "NT.Blazor.Contracts and NT.Blazor.Contracts.Abstractions versions differ",
        "NT.Blazor.Contracts {0} generates code for NT.Blazor.Contracts.Abstractions {0}, but this project references version {1}; use the same version of both packages",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedClass = new(
        "NTBC0002", "Unsupported class",
        "'{0}' cannot be nested, generic, static or abstract",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor VersioningNotReferenced = new(
        "NTBC0012", "Asp.Versioning.Http is required",
        "'{0}' declares API versions, so the server project must reference Asp.Versioning.Http (and call AddApiVersioning())",
        _category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private const string _category = "NT.Blazor.Contracts";

    private static readonly Dictionary<string, DiagnosticDescriptor> _byId = new[] {
        MustBePartial, UnsupportedClass, NoContract, ClientMissingHttpAttribute, EndpointSkipped, NotAwaitable, DuplicateEndpointName, ImplementationAuthorizationIgnored, OverloadPermissionsDiffer,
        AmbiguousConverter, VersioningNotReferenced, NeutralRouteHasVersion, FileWithoutName,
        PrimaryConstructorWithoutHttpClient, FilterIgnored, InvalidApiVersion,
    }.ToDictionary(d => d.Id);

    public static void Report(SourceProductionContext context, IEnumerable<DiagnosticInfo> diagnostics) {
        foreach (var diagnostic in diagnostics) {
            context.ReportDiagnostic(ToDiagnostic(diagnostic));
        }
    }

    public static Diagnostic ToDiagnostic(DiagnosticInfo info) => Diagnostic.Create(
            _byId[info.Id],
            info.Location?.ToLocation(),
            info.Args.Select(a => (object)a).ToArray()
        );
}