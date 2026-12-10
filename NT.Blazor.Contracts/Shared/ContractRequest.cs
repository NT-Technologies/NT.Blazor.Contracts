using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Where a contract method's attributes put each parameter on the wire. The client sends requests and the server binds them from this one reading, so the two always agree.
/// </summary>
internal sealed class ContractRequest(string verb, string path, IReadOnlyList<ContractRequest.Parameter> parameters) {
    public IReadOnlyList<Parameter> Parameters { get; } = parameters;

    public string Path { get; } = path;

    public string Verb { get; } = verb;

    /// <summary>
    ///     {id}, {id:int}, {*rest}, {**rest}; group 1 is the name. A constraint can hold escaped braces: {id:regex(^\d{{2}}$)}.
    /// </summary>
    public static readonly Regex Placeholder = new(@"(?<!\{)\{(?!\{)\*{0,2}([^{}:=?]+)(?:[^{}]|\{\{|\}\})*\}");

    private const string _bodyAttribute = "NT.Blazor.Contracts.NTBodyAttribute";

    private const string _fileAttribute = "NT.Blazor.Contracts.NTFileAttribute";

    private const string _headerAttribute = "NT.Blazor.Contracts.NTHeaderAttribute";

    private const string _queryAttribute = "NT.Blazor.Contracts.NTQueryAttribute";

    /// <summary>
    ///     The public settable (or init) instance properties a query object is flattened into: what [AsParameters] binds, and what a BindAsync type reads back.
    ///     Computed get-only properties are left out.
    /// </summary>
    public static IEnumerable<IPropertySymbol> QueryProperties(ITypeSymbol type) {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var current = Unwrap(type); current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType) {
            foreach (var property in current.GetMembers().OfType<IPropertySymbol>()) {
                if (property is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, GetMethod.DeclaredAccessibility: Accessibility.Public, SetMethod.DeclaredAccessibility: Accessibility.Public }
                    && seen.Add(property.Name)) {
                    yield return property;
                }
            }
        }
    }

    /// <summary>
    ///     A Stream, or a collection of them: sent as multipart/form-data file parts.
    /// </summary>
    public static bool IsFile(ITypeSymbol type) => IsStream(CollectionElement(type) ?? type);

    /// <summary>
    ///     Null, with the reason, when the method's request can't be expressed.
    /// </summary>
    public static ContractRequest? Read(IMethodSymbol method, out string? reason) {
        var (request, why) = Parse(method);
        reason = why;
        return request;
    }

    /// <summary>
    ///     [AsParameters] binds simple values and arrays of them; a type with its own BindAsync reads whatever it likes, so collections and key/value pairs are sent too.
    /// </summary>
    private static bool IsQueryProperty(ITypeSymbol owner, ITypeSymbol property) =>
        HasBindAsync(owner)
            ? IsSimpleOrCollectionOfSimple(property) || IsKeyValueOfSimple(property) || (CollectionElement(property) is { } element && IsKeyValueOfSimple(element))
            : IsSimple(property) || (property is IArrayTypeSymbol array && IsSimple(array.ElementType));

    private static bool IsStream(ITypeSymbol? type) {
        for (; type is not null; type = type.BaseType) {
            if (type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() == "System.IO.Stream") {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     A type (or the items of a collection) with a public Stream property, which no endpoint can bind.
    /// </summary>
    private static bool HoldsStream(ITypeSymbol type) {
        for (var current = CollectionElement(type) ?? type; current is not null; current = current.BaseType) {
            if (current.GetMembers().OfType<IPropertySymbol>().Any(p => p is { IsStatic: false, DeclaredAccessibility: Accessibility.Public } && IsStream(p.Type))) {
                return true;
            }
        }

        return false;
    }

    private static string BindName(IParameterSymbol parameter) =>
        GetAttribute(parameter, "NT.Blazor.Contracts.NTAliasAsAttribute")?.ConstructorArguments.FirstOrDefault().Value as string ?? parameter.Name;

    private static (ContractRequest? Request, string? Reason) Parse(IMethodSymbol method) {
        static (ContractRequest?, string?) Fail(string reason) => (null, reason);

        if (GetHttp(method) is not { } http) {
            return Fail("the interface method has no HTTP attribute ([NTHttpGet] etc.)");
        }

        var (verb, path) = http;
        if (Placeholder.Replace(path, "").Contains("?")) {
            return Fail("query strings in the route template are not supported; use method parameters instead");
        }

        var matches = Placeholder.Matches(path).Cast<Match>().ToList();
        if (matches.Any(m => m.Value.EndsWith("?}", StringComparison.Ordinal))) {
            return Fail("optional route values like {id?} are not supported; declare a route without the segment instead");
        }

        // The API version segment is Asp.Versioning's, filled from the contract's version: a parameter of the same name is a query value
        var placeholders = matches.Where(m => !ApiVersions.HasVersionPlaceholder(m.Value)).Select(m => m.Groups[1].Value.Trim()).ToList();
        if (placeholders.Any(p => p.Contains("."))) {
            return Fail("round-tripped object placeholders like {obj.Property} are not supported");
        }

        string? FindPlaceholder(string name) => placeholders.FirstOrDefault(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));

        // Not marked or named as a query value, header or route value, and not a simple value: it travels as a body or a JSON form field
        bool IsComplex(IParameterSymbol p) => !HasAttribute(p, _queryAttribute) && !HasAttribute(p, _headerAttribute)
            && FindPlaceholder(BindName(p)) is null && !IsSimpleOrCollectionOfSimple(p.Type);

        // A file parameter makes the request multipart/form-data: simple values become form fields beside the files, and complex values JSON form fields
        var multipart = method.Parameters.Any(p => IsFile(p.Type));
        if (multipart && verb is not ("POST" or "PUT" or "PATCH")) {
            return Fail("file parameters need POST, PUT or PATCH");
        }
        if (!multipart && method.Parameters.Count(p => HasAttribute(p, _bodyAttribute)) > 1) {
            return Fail("only one parameter can be the body ([NTBody])");
        }

        // [NTFile(ContentType = nameof(type), FileName = nameof(name))] links each file to the parameters describing it: strings, or for a collection of streams, collections of strings
        var files = new Dictionary<IParameterSymbol, (IParameterSymbol ContentType, IParameterSymbol? FileName)>(SymbolEqualityComparer.Default);
        var details = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        foreach (var file in method.Parameters.Where(p => IsFile(p.Type))) {
            var attribute = GetAttribute(file, _fileAttribute);
            string? Named(string property) => attribute?.NamedArguments.FirstOrDefault(a => a.Key == property).Value.Value as string;
            if (Named("ContentType") is not { } contentTypeName) {
                return Fail($"file parameter '{file.Name}' needs [NTFile(ContentType = nameof(...))] naming the parameter that holds its content type");
            }

            var several = CollectionElement(file.Type) is not null;
            IParameterSymbol? Linked(string name) {
                var linked = method.Parameters.FirstOrDefault(p => p.Name == name);
                var text = linked is null ? null : several ? CollectionElement(linked.Type) : linked.Type;
                return text?.SpecialType == SpecialType.System_String && details.Add(linked!) ? linked : null;
            }

            var contentType = Linked(contentTypeName);
            var fileNameName = Named("FileName");
            var fileName = fileNameName is null ? null : Linked(fileNameName);
            if (contentType is null || (fileNameName is not null && fileName is null)) {
                return Fail($"[NTFile] on '{file.Name}' must name {(several ? "collections of strings, one item per stream" : "string parameters")} that no other file uses");
            }

            files[file] = (contentType, fileName);
        }

        // A single remaining complex parameter is the body for POST/PUT/PATCH/QUERY
        IParameterSymbol? implicitBody = null;
        if (!multipart && verb is "POST" or "PUT" or "PATCH" or "QUERY" && !method.Parameters.Any(p => HasAttribute(p, _bodyAttribute))) {
            var candidates = method.Parameters
                .Where(p => !IsCancellationToken(p.Type) && IsComplex(p))
                .ToList();
            if (candidates.Count == 1) {
                implicitBody = candidates[0];
            }
        }

        var parameters = new List<Parameter>();
        foreach (var p in method.Parameters) {
            if (p.RefKind != RefKind.None) {
                return Fail($"parameter '{p.Name}' is passed by reference");
            }

            if (IsCancellationToken(p.Type)) {
                parameters.Add(new Parameter(p, Binding.CancellationToken, p.Name));
                continue;
            }
            if (files.TryGetValue(p, out var file)) {
                parameters.Add(new Parameter(p, Binding.File, BindName(p), file.ContentType, file.FileName));
            }
            else if (details.Contains(p)) {
                parameters.Add(new Parameter(p, Binding.FileDetail, p.Name));
            }
            else if (HoldsStream(p.Type)) {
                return Fail($"'{p.Name}' holds a Stream, which can't be bound; send files as Stream parameters with [NTFile], or implement this method yourself (client: write it in the partial class; server: [ExcludeEndpoint] and map it by hand)");
            }
            else if (multipart && (HasAttribute(p, _bodyAttribute) || IsComplex(p))) {
                parameters.Add(new Parameter(p, Binding.FormJson, BindName(p)));
            }
            else if (HasAttribute(p, _bodyAttribute) || SymbolEqualityComparer.Default.Equals(p, implicitBody)) {
                parameters.Add(new Parameter(p, Binding.Body, p.Name));
            }
            else if (GetAttribute(p, _headerAttribute) is { } header) {
                if (!IsSimple(p.Type)) {
                    return Fail($"header parameter '{p.Name}' must be a simple value");
                }

                parameters.Add(new Parameter(p, Binding.Header, header.ConstructorArguments.FirstOrDefault().Value as string ?? p.Name));
            }
            else if (FindPlaceholder(BindName(p)) is { } placeholder) {
                if (!IsSimple(p.Type)) {
                    return Fail($"route parameter '{p.Name}' must be a simple value");
                }

                parameters.Add(new Parameter(p, Binding.Route, placeholder));
            }
            else if (IsSimpleOrCollectionOfSimple(p.Type)) {
                // In a multipart request, kept out of the URL (which has a length limit and ends up in server logs) unless marked [NTQuery]
                parameters.Add(new Parameter(p, multipart && !HasAttribute(p, _queryAttribute) ? Binding.Form : Binding.Query, BindName(p)));
            }
            else if (CollectionElement(p.Type) is not null || IsNonArrayCollection(p.Type)) {
                return Fail($"collection parameter '{p.Name}' must hold simple values to bind from the query string");
            }
            else if (QueryProperties(p.Type).FirstOrDefault(q => !IsQueryProperty(p.Type, q.Type)) is { } nested) {
                return Fail(HasBindAsync(p.Type)
                    ? $"property '{nested.Name}' of query object '{p.Name}' must be a simple value, a key/value pair of them, or a collection of either"
                    : $"property '{nested.Name}' of query object '{p.Name}' must be a simple value or an array of them (or give the type a BindAsync method)");
            }
            else {
                // A complex query object is flattened into one query parameter per property
                parameters.Add(new Parameter(p, Binding.QueryObject, p.Name));
            }
        }

        return (new ContractRequest(verb, path, parameters), null);
    }

    public enum Binding { Route, Query, QueryObject, Header, Body, CancellationToken, File, FileDetail, Form, FormJson }

    /// <summary>
    ///     A parameter and the name it's sent under: its route placeholder, query key, header or form field. A file also has the parameters holding its content type and, optionally, file name
    ///     (FileDetail bindings).
    /// </summary>
    public sealed class Parameter(IParameterSymbol symbol, Binding binding, string name, IParameterSymbol? contentType = null, IParameterSymbol? fileName = null) {
        public Binding Binding { get; } = binding;
        public IParameterSymbol? ContentType { get; } = contentType;
        public IParameterSymbol? FileName { get; } = fileName;
        public string Name { get; } = name;
        public IParameterSymbol Symbol { get; } = symbol;
    }
}