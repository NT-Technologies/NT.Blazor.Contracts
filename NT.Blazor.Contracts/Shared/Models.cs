using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NT.Blazor.Contracts.Generator;

internal enum AwaitKind {
    None,
    Task,
    TaskOfT,
    ValueTask,
    ValueTaskOfT,
}

internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan) {
    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);

    public static LocationInfo? From(Location? location) =>
        location?.SourceTree is null
            ? null
            : new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
}

internal sealed record DiagnosticInfo(string Id, LocationInfo? Location, EquatableArray<string> Args) {
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, Location? location, params string[] args) =>
        new(descriptor.Id, LocationInfo.From(location), new EquatableArray<string>(args));
}

/// <summary>
///     Everything needed to re-declare and forward an interface method.
/// </summary>
internal sealed record MethodShape(
    string Name,
    string ReturnType,
    string Parameters,
    string Arguments,
    string TypeParameters,
    bool IsGeneric,
    string DeclaringInterface,
    AwaitKind Await,
    bool ByRef) {
    /// <summary>"public " unless the method is generic, which is implemented explicitly so constraints are inherited from the interface.</summary>
    public string Access => IsGeneric ? "" : "public ";

    public bool ReturnsValue => Await is AwaitKind.TaskOfT or AwaitKind.ValueTaskOfT;

    public string Signature => IsGeneric
        ? $"{ReturnType} {DeclaringInterface}.{Name}{TypeParameters}({Parameters})"
        : $"{ReturnType} {Name}({Parameters})";
}

/// <summary>
///     One authorization metadata array per contract method, in ContractMethods order (M0, M1...).
/// </summary>
internal sealed record PermissionInfo(string MethodName, string Metadata, bool RequiresAuthorization);

internal sealed record ContractModel(
    string? Namespace,
    string Name,
    string ContractType,
    EquatableArray<PermissionInfo> Methods,
    EquatableArray<DiagnosticInfo> Diagnostics);

internal sealed record ClientModel(
    string? Namespace,
    string ClassName,
    ContractModel? Contract,
    bool GenerateConstructor,
    string? PrimaryHttpClient,
    EquatableArray<ClientMethod> Methods,
    EquatableArray<DiagnosticInfo> Diagnostics,
    bool IsValid,
    bool IsDefault = false);

/// <summary>
///     One contract method on the client. Transport is null when the method can't be sent over HTTP (NTBC0004). Converter is the call that turns the transport's result into the contract's (null
///     passes it through); Implemented means you wrote it yourself, so only the transport method is generated.
/// </summary>
internal sealed record ClientMethod(MethodShape Shape, TransportMethod? Transport, string? Converter, bool ConverterTakesTask, bool Implemented);

/// <summary>
///     A method on the generated transport: the contract's parameters, an IContractResponse return type, and the statements that send the request.
/// </summary>
internal sealed record TransportMethod(string ReturnType, string Parameters, EquatableArray<string> Body);

/// <summary>
///     DocName is the contract parameter whose &lt;param&gt; doc describes it; null when OpenAPI shows no description (e.g. CancellationToken).
/// </summary>
/// <remarks>
///     An empty Declaration has no lambda parameter of its own (a file collection, or a file's content type or name, read from the upload); an empty Argument passes nothing to the
///     contract (<c>__files</c> and <c>__jsonOptions</c>).
/// </remarks>
internal sealed record EndpointParam(string Declaration, string Argument, string? DocName);

/// <summary>
///     ResultType is the success value's type (null for Task/ValueTask). DocXml holds the method's doc comment when the contract is in source; otherwise the generator looks DocId up in the
///     referenced project's documentation file. Streams is true for an IAsyncEnumerable success
///     value, sent as server-sent events. Bodiless is true for a POST with no body or form, which a plain HTML form on another site can send.
/// </summary>
internal sealed record EndpointInfo(string Verb, string Path, string Name, EquatableArray<EndpointParam> Parameters, string? ResultType, string DocId, string? DocXml, bool Streams, bool Bodiless,
    EquatableArray<string> Conventions = default, bool DefaultTags = true);

/// <summary>
///     One method entry from a documentation file: its documentation ID ( <c>M:Ns.IContract.Method(System.Int32)</c>) and XML.
/// </summary>
internal sealed record DocMember(string Id, string Xml);

/// <summary>
///     An endpoint name and where its method is, kept out of <see cref="ServerModel" /> so moving code doesn't invalidate the cached model.
/// </summary>
internal sealed record EndpointName(string Name, LocationInfo? Location);

/// <summary>
///     Converter turns the method's result into the endpoint's IResult (null returns it as-is). Failure builds the failed result the decorator returns when access is denied (null throws instead).
///     Versions are this method's Asp.Versioning conventions, as statements on <c>endpoint</c>.
/// </summary>
internal sealed record ServerMethod(
    MethodShape Shape,
    EndpointInfo? Endpoint,
    string? Converter,
    bool ConverterTakesTask,
    string? Failure,
    bool FailureTakesAccess,
    EquatableArray<string> Versions);

/// <summary>
///     Versions are the contract's Asp.Versioning conventions (HasApiVersion..., IsApiVersionNeutral) as statements on its versioned group; empty when the contract isn't versioned.
/// </summary>
internal sealed record ServerModel(
    string? Namespace,
    string ClassName,
    string ImplementationType,
    string ContractType,
    ContractModel? Contract,
    string Accessibility,
    EquatableArray<string> Versions,
    EquatableArray<ServerMethod> Methods,
    EquatableArray<DiagnosticInfo> Diagnostics,
    bool IsValid);