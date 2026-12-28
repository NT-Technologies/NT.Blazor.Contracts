using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

internal static class ServerGeneration {
    private const string _excludeEndpointAttribute = "NT.Blazor.Contracts.ExcludeEndpointAttribute";

    private const string _tryAddScoped = "global::Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped";

    private const string _getRequiredService = "global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService";

    private const string _contractUser = "global::NT.Blazor.Contracts.ContractUser";

    private const string _addEndpointFilter = "global::Microsoft.AspNetCore.Http.EndpointFilterExtensions.AddEndpointFilter";

    // "GetByEmail" -> "Get By Email", "ExportHTMLReport" -> "Export HTML Report"
    private static readonly Regex _wordBoundary = new(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])");

    public static (ServerModel Model, EquatableArray<EndpointName> Names) Build(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken) {
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var syntax = (ClassDeclarationSyntax)context.TargetNode;
        var location = syntax.Identifier.GetLocation();
        var ns = Namespace(type);
        var diagnostics = new List<DiagnosticInfo>();

        (ServerModel, EquatableArray<EndpointName>) Invalid() => (new(ns, type.Name, "", "", null, "", EquatableArray<string>.Empty, EquatableArray<ServerMethod>.Empty,
            new EquatableArray<DiagnosticInfo>([.. diagnostics]), false), EquatableArray<EndpointName>.Empty);

        if (!IsFirstAttributed(context)) {
            return Invalid();
        }
        if (!IsSupportedClass(type)) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.UnsupportedClass, location, type.Name));
            return Invalid();
        }

        var contract = ResolveContract(type, context.Attributes[0], out var error);
        if (contract is null || UnsupportedMember(contract) is { } unsupported && (error = unsupported) is not null) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NoContract, location, type.Name, error));
            return Invalid();
        }

        WarnIgnoredAuthorization(type, type.Name, diagnostics);

        var compilation = context.SemanticModel.Compilation;
        var converters = Converters.Registered(compilation);
        var versioned = IsVersioned(contract);
        if (versioned && compilation.GetTypeByMetadataName("Asp.Versioning.Builder.IVersionedEndpointRouteBuilder") is null) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.VersioningNotReferenced, location, contract.Name));
            versioned = false;
        }

        // The class's endpoint attributes apply to every endpoint, before each method's own
        var classConventions = EndpointAttributes.Conventions(type, type.Name, compilation, diagnostics);
        var classTags = EndpointAttributes.HasTags(type);

        var methods = new List<ServerMethod>();
        var names = new List<EndpointName>();
        foreach (var method in ContractMethods(contract)) {
            cancellationToken.ThrowIfCancellationRequested();

            var implementation = type.FindImplementationForInterfaceMember(method) as IMethodSymbol;
            var methodLocation = implementation?.Locations.FirstOrDefault(l => l.IsInSource) ?? location;
            var displayName = $"{method.ContainingType.Name}.{method.Name}";
            var shape = Shape(method);

            if (shape.Await == AwaitKind.None) {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NotAwaitable, methodLocation, displayName));
            }
            if (implementation is not null) {
                WarnIgnoredAuthorization(implementation, $"{type.Name}.{implementation.Name}", diagnostics);
            }

            var result = shape.ReturnsValue ? ((INamedTypeSymbol)method.ReturnType).TypeArguments[0] : null;
            var converter = Converters.FindServer(converters, method.ReturnType, result, out var ambiguous);
            var ambiguousFailure = false;
            var failure = result is null ? null : Converters.FindFailure(converters, result, out ambiguousFailure);
            if (ambiguous || ambiguousFailure) {
                var match = ambiguous ? converter!.Value : failure!.Value;
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.AmbiguousConverter, methodLocation, displayName, match.Method.ContainingType.Name + "." + match.Method.Name));
            }

            EndpointInfo? endpoint = null;
            if (implementation is null || !HasAttribute(implementation, _excludeEndpointAttribute)) {
                // A converted result (e.g. INTResult<User>) sends its value: the type argument, or nothing
                var success = converter is null ? result
                    : result is INamedTypeSymbol { TypeArguments.Length: 1 } wrapper ? wrapper.TypeArguments[0]
                    : null;
                endpoint = BuildEndpoint(method, success, out var reason);
                if (reason is not null) {
                    diagnostics.Add(DiagnosticInfo.Create(Diagnostics.EndpointSkipped, methodLocation, displayName, reason));
                }
                if (endpoint is not null) {
                    if (ApiVersions.HasVersionPlaceholder(endpoint.Path) && (ApiVersions.IsNeutral(contract) || ApiVersions.IsNeutral(method))) {
                        diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NeutralRouteHasVersion, methodLocation, displayName));
                    }

                    var conventions = implementation is null ? [] : EndpointAttributes.Conventions(implementation, $"{type.Name}.{implementation.Name}", compilation, diagnostics);
                    endpoint = endpoint with {
                        Name = EndpointAttributes.Name(implementation) ?? endpoint.Name,
                        Conventions = new([.. classConventions, .. conventions]),
                        DefaultTags = !classTags && !EndpointAttributes.HasTags(implementation),
                    };
                }
            }

            if (endpoint is not null) {
                names.Add(new EndpointName(endpoint.Name, LocationInfo.From(methodLocation)));
            }
            methods.Add(new ServerMethod(shape, endpoint,
                converter?.Call, converter?.TakesTask ?? false, failure?.Call, failure?.TakesTask ?? false,
                versioned ? MethodVersions(method) : EquatableArray<string>.Empty));
        }

        return (new ServerModel(
            ns,
            type.Name,
            Fqn(type),
            Fqn(contract),
            ContractGeneration.Build(contract, location),
            IsPublic(type) && IsPublic(contract) ? "public" : "internal",
            versioned ? ContractVersions(contract) : EquatableArray<string>.Empty,
            new EquatableArray<ServerMethod>([.. methods]),
            new EquatableArray<DiagnosticInfo>([.. diagnostics]),
            true), new EquatableArray<EndpointName>([.. names]));
    }

    /// <summary>Authorization now lives on the contract interface; attributes on the implementation would silently do nothing.</summary>
    private static void WarnIgnoredAuthorization(ISymbol symbol, string displayName, List<DiagnosticInfo> diagnostics) {
        foreach (var attribute in symbol.GetAttributes().Where(IsAuthorizationAttribute)) {
            var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? symbol.Locations.FirstOrDefault();
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.ImplementationAuthorizationIgnored, location, attribute.AttributeClass!.Name, displayName));
        }
    }

    private const string _conventionExtensions = "global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilderExtensions";

    private static bool IsVersioned(INamedTypeSymbol contract) =>
        ApiVersions.Declared(contract).Any() || ApiVersions.IsNeutral(contract)
        || ContractMethods(contract).Any(m => ApiVersions.Declared(m).Any() || ApiVersions.MappedTo(m).Any() || ApiVersions.IsNeutral(m));

    /// <summary>Conventions on the contract's versioned group (<c>api</c>): its declared versions, or neutral.</summary>
    private static EquatableArray<string> ContractVersions(INamedTypeSymbol contract) =>
        new(
        [
            .. ApiVersions.Declared(contract).Select(a => HasVersion("api", a)),
            .. ApiVersions.IsNeutral(contract) ? [$"{_conventionExtensions}.IsApiVersionNeutral(api);"] : Array.Empty<string>(),
        ]);

    private static string HasVersion(string target, AttributeData attribute) =>
        $"{_conventionExtensions}.{(ApiVersions.IsDeprecated(attribute) ? "HasDeprecatedApiVersion" : "HasApiVersion")}({target}, {ContractGeneration.AttributeSource(attribute)}.Versions[0]);";

    /// <summary>Conventions on one endpoint: [MapToApiVersion], method-level [ApiVersion], or neutral.</summary>
    private static EquatableArray<string> MethodVersions(IMethodSymbol method) =>
        new(
        [
            .. ApiVersions.MappedTo(method).Select(a => $"{_conventionExtensions}.MapToApiVersion(endpoint, {ContractGeneration.AttributeSource(a)}.Versions[0]);"),
            .. ApiVersions.Declared(method).Select(a => HasVersion("endpoint", a)),
            .. ApiVersions.IsNeutral(method) ? [$"{_conventionExtensions}.IsApiVersionNeutral(endpoint);"] : Array.Empty<string>(),
        ]);

    private static EndpointInfo? BuildEndpoint(IMethodSymbol method, ITypeSymbol? success, out string? reason) {
        if (ContractRequest.Read(method, out reason) is not { } request) {
            return null;
        }

        if (method.IsGenericMethod) {
            reason = "generic methods cannot be mapped to endpoints";
            return null;
        }

        var parameters = request.Parameters.Select(p => {
            var name = Id(p.Symbol.Name);
            var typeName = Fqn(p.Symbol.Type);
            var nullable = p.Symbol.Type.NullableAnnotation == NullableAnnotation.Annotated;
            var fromForm = $"[global::Microsoft.AspNetCore.Mvc.FromForm(Name = {Literal(p.Name)})]";
            var fromValue = p.Binding == ContractRequest.Binding.Form ? fromForm : $"[global::Microsoft.AspNetCore.Mvc.FromQuery(Name = {Literal(p.Name)})]";
            return p.Binding switch {
                // Minimal APIs bind CancellationToken to HttpContext.RequestAborted
                ContractRequest.Binding.CancellationToken => new EndpointParam($"{typeName} {name}", name, null),
                // Several files under one name are read from the shared __files parameter added below
                ContractRequest.Binding.File when CollectionElement(p.Symbol.Type) is { } element => new EndpointParam("",
                    FromArray(p.Symbol.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), element, FromFiles(p.Name, "OpenReadStream()")), null),
                ContractRequest.Binding.File => new EndpointParam($"{fromForm} global::Microsoft.AspNetCore.Http.IFormFile{(nullable ? "?" : "")} {name}",
                    $"{name}{(nullable ? "?" : "")}.OpenReadStream()", p.Symbol.Name),
                // The content type or file name [NTFile] links to a file, from the upload
                ContractRequest.Binding.FileDetail => new EndpointParam("", FileDetail(request, p), null),
                // A JSON form field, read with the app's JSON options; malformed JSON is a 400
                ContractRequest.Binding.FormJson => new EndpointParam($"{fromForm} string{(nullable ? "?" : "")} {name}",
                    (nullable ? $"{name} is null ? default : " : "") + $"FormJson<{typeName}>({name}, __jsonOptions.Value.SerializerOptions, {Literal(p.Name)}, {(nullable ? "false" : "true")})" + (nullable ? "" : "!"), p.Symbol.Name),
                ContractRequest.Binding.Body => new EndpointParam($"[global::Microsoft.AspNetCore.Mvc.FromBody] {typeName} {name}", name, p.Symbol.Name),
                ContractRequest.Binding.Header => new EndpointParam($"[global::Microsoft.AspNetCore.Mvc.FromHeader(Name = {Literal(p.Name)})] {typeName} {name}", name, p.Symbol.Name),
                ContractRequest.Binding.Route => new EndpointParam($"[global::Microsoft.AspNetCore.Mvc.FromRoute(Name = {Literal(p.Name)})] {typeName} {name}", name, p.Symbol.Name),
                // ASP.NET Core 10 can't build an endpoint that binds string[] from a form (it rejects string's TryParse), so string form fields bind as StringValues
                ContractRequest.Binding.Form when CollectionElement(p.Symbol.Type) is { SpecialType: SpecialType.System_String } element =>
                    new EndpointParam($"{fromForm} global::Microsoft.Extensions.Primitives.StringValues{(nullable ? "?" : "")} {name}",
                        (nullable ? $"{name} is null ? null : " : "") + FromArray(p.Symbol.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), element,
                            $"global::System.Linq.Enumerable.ToArray(global::System.Linq.Enumerable.OfType<string>({name}{(nullable ? ".Value" : "")}))"), p.Symbol.Name),
                // Query values and form fields bind alike: collections as an array (repeated keys or fields), converted to the parameter's type
                ContractRequest.Binding.Query or ContractRequest.Binding.Form when p.Symbol.Type is not IArrayTypeSymbol && CollectionElement(p.Symbol.Type) is { } element =>
                    new EndpointParam($"{fromValue} {Fqn(element)}[]{(p.Symbol.Type.NullableAnnotation == NullableAnnotation.Annotated ? "?" : "")} {name}", FromArray(p.Symbol.Type, element, name), p.Symbol.Name),
                ContractRequest.Binding.Query or ContractRequest.Binding.Form => new EndpointParam($"{fromValue} {typeName} {name}", name, p.Symbol.Name),
                // A type with BindAsync binds itself from the request
                _ when HasBindAsync(p.Symbol.Type) => new EndpointParam($"{typeName} {name}", name, null),
                // OpenAPI lists the query object's properties, not the parameter
                _ => new EndpointParam($"[global::Microsoft.AspNetCore.Http.AsParameters] {Fqn(p.Symbol.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated))} {name}", name, null),
            };
        }).ToList();

        // Shared by the file collections and JSON fields; no argument of their own
        if (request.Parameters.Any(p => p.Binding == ContractRequest.Binding.File && CollectionElement(p.Symbol.Type) is not null)) {
            parameters.Add(new EndpointParam("global::Microsoft.AspNetCore.Http.IFormFileCollection __files", "", null));
        }
        if (request.Parameters.Any(p => p.Binding == ContractRequest.Binding.FormJson)) {
            parameters.Add(new EndpointParam("[global::Microsoft.AspNetCore.Mvc.FromServices] global::Microsoft.Extensions.Options.IOptions<global::Microsoft.AspNetCore.Http.Json.JsonOptions> __jsonOptions", "", null));
        }

        var resultType = success is null ? null : Fqn(success.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        var docXml = method.GetDocumentationCommentXml(expandIncludes: true);

        return new EndpointInfo(request.Verb, request.Path, EndpointName(method), new EquatableArray<EndpointParam>([.. parameters]),
            resultType, method.GetDocumentationCommentId() ?? "", string.IsNullOrWhiteSpace(docXml) ? null : docXml, AsyncItem(success) is not null,
            request.Verb == "POST" && !request.Parameters.Any(p => p.Binding is ContractRequest.Binding.Body or ContractRequest.Binding.File or ContractRequest.Binding.FormJson));
    }

    /// <summary>
    ///     The ContentType or FileName of the upload a detail parameter describes: one value, or one per file for a collection of streams.
    /// </summary>
    private static string FileDetail(ContractRequest request, ContractRequest.Parameter detail) {
        bool Is(IParameterSymbol? linked) => SymbolEqualityComparer.Default.Equals(linked, detail.Symbol);
        var file = request.Parameters.First(f => Is(f.ContentType) || Is(f.FileName));
        var property = Is(file.ContentType) ? "ContentType" : "FileName";
        if (CollectionElement(file.Symbol.Type) is not null) {
            return FromArray(detail.Symbol.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated), CollectionElement(detail.Symbol.Type)!, FromFiles(file.Name, property));
        }

        return file.Symbol.Type.NullableAnnotation != NullableAnnotation.Annotated ? $"{Id(file.Symbol.Name)}.{property}"
            : $"{Id(file.Symbol.Name)}?.{property}" + (detail.Symbol.Type.NullableAnnotation == NullableAnnotation.Annotated ? "" : "!");
    }

    private static string FromFiles(string part, string member) =>
        $"global::System.Linq.Enumerable.ToArray(global::System.Linq.Enumerable.Select(__files.GetFiles({Literal(part)}), __file => __file.{member}))";

    /// <summary>
    ///     The bound array as the parameter's collection type: arrays already are IEnumerable, IReadOnlyList, IList etc.; lists and sets are copied.
    /// </summary>
    private static string FromArray(ITypeSymbol type, ITypeSymbol element, string name) {
        var collection = type.OriginalDefinition.ToDisplayString() switch {
            "System.Collections.Generic.List<T>" => "List",
            "System.Collections.Generic.HashSet<T>" or "System.Collections.Generic.ISet<T>" or "System.Collections.Generic.IReadOnlySet<T>" => "HashSet",
            _ => null,
        };
        if (collection is null) {
            return name;
        }

        var create = $"new global::System.Collections.Generic.{collection}<{Fqn(element)}>({name})";
        return type.NullableAnnotation == NullableAnnotation.Annotated ? $"{name} is null ? null : {create}" : create;
    }

    /// <summary>[DisplayName] on the interface method, otherwise the method name without "Async", split into words.</summary>
    private static string EndpointName(IMethodSymbol method) {
        if (GetAttribute(method, "System.ComponentModel.DisplayNameAttribute")?.ConstructorArguments.FirstOrDefault().Value is string displayName
            && !string.IsNullOrWhiteSpace(displayName)) {
            return displayName;
        }

        var name = method.Name.Length > "Async".Length && method.Name.EndsWith("Async", StringComparison.Ordinal)
            ? method.Name.Substring(0, method.Name.Length - "Async".Length)
            : method.Name;
        return _wordBoundary.Replace(name, " ");
    }

    public static void Emit(SourceProductionContext context, ServerModel model) {
        if (!model.IsValid) {
            return;
        }

        var name = model.ClassName;
        var decoratorClass = $"{name}AuthorizationDecorator";

        var w = new CodeWriter().Header(model.Namespace);
        w.Line("/// <summary>");
        w.Line($"/// Wraps <see cref=\"{name}\"/> and enforces the contract's [Authorize]/[AllowAnonymous] attributes for calls that");
        w.Line("/// don't go through HTTP (interactive server rendering and prerendering). Each call also sets IContractUser to the user it checked.");
        w.Line("/// </summary>");
        w.Open($"{model.Accessibility} sealed class {decoratorClass}({model.ImplementationType} inner, global::NT.Blazor.Contracts.IContractAuthorizer<{model.ContractType}> __authorizer) : {model.ContractType}");
        // Typed as the contract, so calls resolve through the interface (explicit implementations, generic methods)
        w.Line($"private readonly {model.ContractType} _inner = inner;");

        for (var i = 0; i < model.Methods.Count; i++) {
            w.Line();
            EmitDecoratorMethod(w, model.Methods[i], $"{ContractGeneration.PermissionsClass(model.Contract!)}.M{i}");
        }

        context.AddSource(HintName(model.Namespace, name, "Authorization"), w.ToString());
    }

    /// <summary>Endpoint names must be unique across every [GenerateEndpoints] class in the project.</summary>
    public static void ReportDuplicateNames(SourceProductionContext context, ImmutableArray<EquatableArray<EndpointName>> classes) {
        foreach (var duplicate in classes.SelectMany(c => c).GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)) {
            foreach (var endpoint in duplicate) {
                context.ReportDiagnostic(Diagnostics.ToDiagnostic(new DiagnosticInfo(Diagnostics.DuplicateEndpointName.Id, endpoint.Location, new EquatableArray<string>([duplicate.Key]))));
            }
        }
    }

    /// <summary>One AddNTContracts/MapNTContracts pair covering every [GenerateEndpoints] class in the project.</summary>
    public static void EmitRegistration(SourceProductionContext context, ImmutableArray<ServerModel> models, ImmutableArray<EquatableArray<DocMember>> docFiles) {
        if (models.IsEmpty) {
            return;
        }

        var docs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var member in docFiles.SelectMany(f => f)) {
            docs[member.Id] = member.Xml;
        }

        var w = new CodeWriter().Header("NT.Blazor.Contracts");
        w.Open("internal static class NTContractsServerExtensions");

        w.Line("/// <summary>");
        w.Line("/// Registers every [GenerateEndpoints] class (used by the HTTP endpoints) and binds each contract to its");
        w.Line("/// authorization decorator, which enforces [Authorize] for in-process calls. Also registers IContractUser, the caller on every path.");
        w.Line("/// </summary>");
        w.Open("public static global::Microsoft.Extensions.DependencyInjection.IServiceCollection AddNTContracts(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services)");
        w.Line($"{_tryAddScoped}(services, typeof(global::NT.Blazor.Contracts.IContractAuthorizer<>), typeof(global::NT.Blazor.Contracts.ContractAuthorizer<>));");
        w.Line($"{_tryAddScoped}<{_contractUser}>(services);");
        w.Line($"{_tryAddScoped}<global::NT.Blazor.Contracts.IContractUser>(services, static provider => {_getRequiredService}<{_contractUser}>(provider));");
        foreach (var model in models) {
            w.Line($"{_tryAddScoped}<{model.ImplementationType}>(services);");
            w.Line($"global::Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddScoped<{model.ContractType}, {Qualified(model.Namespace, model.ClassName + "AuthorizationDecorator")}>(services);");
        }
        w.Line("return services;");
        w.Close().Line();

        w.Line("/// <summary>");
        w.Line("/// Maps one endpoint per contract method, using the routes from its HTTP attributes. Conventions added to the");
        w.Line("/// result apply to every endpoint, versioned or not.");
        w.Line("/// </summary>");
        w.Open("public static global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder MapNTContracts(this global::Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints)");
        w.Line("var group = global::Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapGroup(endpoints, string.Empty);");
        w.Line($"{_addEndpointFilter}(group, SetContractUser);");
        w.Line("var groups = new global::System.Collections.Generic.List<global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder> { group };");
        foreach (var model in models) {
            var permissionsClass = ContractGeneration.PermissionsClass(model.Contract!);
            // A contract's own versions apply to all its methods; without them, only the methods that declare versions join the versioned API
            var hasApi = model.Versions.Count > 0 || model.Methods.Any(m => m.Versions.Count > 0);
            if (hasApi) {
                // One Asp.Versioning API per contract; it can't be nested in a group, so it maps on the root and joins the result
                w.Open();
                w.Line($"var versioned = global::Microsoft.AspNetCore.Builder.IEndpointRouteBuilderExtensions.NewVersionedApi(endpoints, {Literal(model.ClassName)});");
                w.Line("var api = global::Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapGroup(versioned, string.Empty);");
                w.Line($"{_addEndpointFilter}(api, SetContractUser);");
                w.Line("groups.Add(api);");
                foreach (var statement in model.Versions) {
                    w.Line(statement);
                }
            }

            for (var i = 0; i < model.Methods.Count; i++) {
                var method = model.Methods[i];
                if (method.Endpoint is not { } endpoint) {
                    continue;
                }

                var doc = XmlDocs.Load(endpoint.DocXml ?? (docs.TryGetValue(endpoint.DocId, out var xml) ? xml : null));
                var declarations = endpoint.Parameters.Where(p => p.Declaration.Length > 0).Select(p => DescribeParameter(p, doc))
                    .Concat([$"[global::Microsoft.AspNetCore.Mvc.FromServices] {model.ImplementationType} __service"]);
                var arguments = string.Join(", ", endpoint.Parameters.Where(p => p.Argument.Length > 0).Select(p => p.Argument));

                var call = $"(({method.Shape.DeclaringInterface})__service).{method.Shape.Name}({arguments})";
                // An IAsyncEnumerable result without a converter streams as server-sent events
                var (modifier, body) = method.Converter is null ? endpoint.Streams ? ("async ", $"global::Microsoft.AspNetCore.Http.TypedResults.ServerSentEvents(await {call}.ConfigureAwait(false))") : ("", call)
                    : method.ConverterTakesTask ? ("", $"{method.Converter}({call})")
                    : ("async ", $"{method.Converter}(await {call}.ConfigureAwait(false))");

                w.Open();
                var target = model.Versions.Count > 0 || method.Versions.Count > 0 ? "api" : "group";
                w.Line($"var endpoint = global::Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapMethods({target}, {Literal(endpoint.Path)}, new[] {{ {Literal(endpoint.Verb)} }},");
                w.Line($"    {modifier}({string.Join(", ", declarations)}) =>");
                w.Line($"        {body});");
                w.Line($"global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.WithName(endpoint, {Literal(endpoint.Name)});");
                if (endpoint.DefaultTags) {
                    w.Line($"global::Microsoft.AspNetCore.Http.OpenApiRouteHandlerBuilderExtensions.WithTags(endpoint, {Literal(model.ClassName)});");
                }
                w.Line($"global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.WithMetadata(endpoint, {permissionsClass}.M{i});");
                if (endpoint.Bodiless) {
                    w.Line("global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.WithMetadata(endpoint, new global::Microsoft.AspNetCore.Antiforgery.RequireAntiforgeryTokenAttribute());");
                    w.Line("global::Microsoft.AspNetCore.Http.EndpointFilterExtensions.AddEndpointFilter(endpoint, RejectFailedAntiforgery);");
                }
                EmitOpenApi(w, endpoint, doc, method.Converter is not null);
                foreach (var statement in method.Versions.Concat(endpoint.Conventions)) {
                    w.Line(statement);
                }

                w.Close();
            }

            if (hasApi) {
                w.Close();
            }
        }
        w.Line("var conventions = new Conventions(groups);");
        w.Line("// Form and body-less POST endpoints check antiforgery tokens, which needs UseAntiforgery(); an app without antiforgery services (an API for a standalone WebAssembly app) has neither");
        w.Open("if (global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<global::Microsoft.AspNetCore.Antiforgery.IAntiforgery>(endpoints.ServiceProvider) is null)");
        w.Line("global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.DisableAntiforgery(conventions);");
        w.Close();
        w.Line("return conventions;");
        w.Close().Line();

        w.Line("/// <summary>");
        w.Line("/// Sets IContractUser from the request's user on every request, for contract calls from code outside Blazor and the contract endpoints, such as controllers and");
        w.Line("/// other endpoints. Without it, those calls see an anonymous user. Call it after UseAuthentication().");
        w.Line("/// </summary>");
        w.Line("public static global::Microsoft.AspNetCore.Builder.IApplicationBuilder UseNTContractUser(this global::Microsoft.AspNetCore.Builder.IApplicationBuilder app) =>");
        w.Line("    global::Microsoft.AspNetCore.Builder.UseExtensions.Use(app, static (global::Microsoft.AspNetCore.Http.HttpContext context, global::Microsoft.AspNetCore.Http.RequestDelegate next) =>");
        w.Line("    {");
        w.Line("        SetUser(context);");
        w.Line("        return next(context);");
        w.Line("    });");
        w.Line();

        w.Line("/// <summary>Sets IContractUser before the [GenerateEndpoints] class runs, so in-process contract calls it makes are checked against the request's user.</summary>");
        w.Open("private static global::System.Threading.Tasks.ValueTask<object?> SetContractUser(global::Microsoft.AspNetCore.Http.EndpointFilterInvocationContext context, global::Microsoft.AspNetCore.Http.EndpointFilterDelegate next)");
        w.Line("SetUser(context.HttpContext);");
        w.Line("return next(context);");
        w.Close().Line();

        w.Line("private static void SetUser(global::Microsoft.AspNetCore.Http.HttpContext context) =>");
        w.Line($"    {_getRequiredService}<{_contractUser}>(context.RequestServices).SetFromRequest(context.User);");
        w.Line();

        w.Line("/// <summary>A JSON form field beside uploaded files; malformed JSON, or null for a required field, is a 400, as for a JSON body.</summary>");
        w.Open("private static T? FormJson<T>(string json, global::System.Text.Json.JsonSerializerOptions options, string name, bool required)");
        w.Line("T? value;");
        w.Open("try");
        w.Line("value = global::System.Text.Json.JsonSerializer.Deserialize<T>(json, options);");
        w.Close();
        w.Open("catch (global::System.Text.Json.JsonException exception)");
        w.Line("throw new global::Microsoft.AspNetCore.Http.BadHttpRequestException($\"Form field '{name}' isn't valid JSON.\", exception);");
        w.Close();
        w.Line("return value is null && required ? throw new global::Microsoft.AspNetCore.Http.BadHttpRequestException($\"Form field '{name}' is required.\") : value;");
        w.Close().Line();

        w.Line("/// <summary>");
        w.Line("/// A POST with no body can come from a plain HTML form on another site, so it gets the token check form endpoints get. UseAntiforgery() records the result and form binding");
        w.Line("/// rejects a failure; with no form to bind, this does. Under DisableAntiforgery() nothing is recorded and the request goes through; with antiforgery");
        w.Line("/// metadata but no UseAntiforgery(), ASP.NET fails the request before it gets here.");
        w.Line("/// </summary>");
        w.Line("private static global::System.Threading.Tasks.ValueTask<object?> RejectFailedAntiforgery(global::Microsoft.AspNetCore.Http.EndpointFilterInvocationContext context, global::Microsoft.AspNetCore.Http.EndpointFilterDelegate next) =>");
        w.Line("    context.HttpContext.Features.Get<global::Microsoft.AspNetCore.Antiforgery.IAntiforgeryValidationFeature>() is { IsValid: false }");
        w.Line("        ? new global::System.Threading.Tasks.ValueTask<object?>(global::Microsoft.AspNetCore.Http.TypedResults.Problem(\"The antiforgery token is missing or invalid.\", statusCode: 400))");
        w.Line("        : next(context);");
        w.Line();
        if (models.Any(m => m.Methods.Any(x => x.Endpoint?.Conventions.Any(c => c.Contains(EndpointAttributes.ResponseCacheFilter)) == true))) {
            EmitResponseCacheFilter(w);
        }

        w.Line("/// <summary>Applies each convention to every group the contracts were mapped on.</summary>");
        w.Open("private sealed class Conventions(global::System.Collections.Generic.List<global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder> _groups) : global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder");
        w.Line("public void Add(global::System.Action<global::Microsoft.AspNetCore.Builder.EndpointBuilder> convention) => _groups.ForEach(g => g.Add(convention));");
        w.Line("public void Finally(global::System.Action<global::Microsoft.AspNetCore.Builder.EndpointBuilder> finallyConvention) => _groups.ForEach(g => g.Finally(finallyConvention));");

        context.AddSource("NT.Blazor.Contracts.Server.g.cs", w.ToString());
    }

    /// <summary>What MVC's ResponseCacheFilter does before an action, which minimal APIs have no filter for: the profile's Cache-Control, Pragma and Vary headers.</summary>
    private static void EmitResponseCacheFilter(CodeWriter w) {
        const string headerNames = "global::Microsoft.Net.Http.Headers.HeaderNames";
        const string location = "global::Microsoft.AspNetCore.Mvc.ResponseCacheLocation";
        w.Line("/// <summary>");
        w.Line("/// [ResponseCache] on a [GenerateEndpoints] class or method, as MVC's ResponseCacheFilter applies it, except that a response to a signed-in user is never public: it's");
        w.Line("/// that user's data, so a shared cache mustn't keep it. The headers are worked out in MapNTContracts, so a profile without a Duration fails at startup.");
        w.Line("/// </summary>");
        w.Line($"private static global::System.Func<global::Microsoft.AspNetCore.Http.EndpointFilterInvocationContext, global::Microsoft.AspNetCore.Http.EndpointFilterDelegate, global::System.Threading.Tasks.ValueTask<object?>> {EndpointAttributes.ResponseCacheFilter}(global::Microsoft.AspNetCore.Mvc.ResponseCacheAttribute cache, global::System.IServiceProvider services)");
        w.Open();
        w.Line("var profile = cache.GetCacheProfile(global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<global::Microsoft.Extensions.Options.IOptions<global::Microsoft.AspNetCore.Mvc.MvcOptions>>(services).Value);");
        w.Line("var maxAge = profile.NoStore == true ? \"\" : \"max-age=\" + (profile.Duration ?? throw new global::System.InvalidOperationException(\"[ResponseCache] needs a Duration unless NoStore is true.\"));");
        w.Line($"var cacheControl = profile.NoStore == true ? (profile.Location == {location}.None ? \"no-store,no-cache\" : \"no-store\")");
        w.Line($"    : ((profile.Location ?? {location}.Any) switch {{ {location}.Any => \"public,\", {location}.Client => \"private,\", _ => \"no-cache,\" }}) + maxAge;");
        w.Line("var signedIn = cacheControl.StartsWith(\"public,\", global::System.StringComparison.Ordinal) ? \"private,\" + maxAge : cacheControl;");
        w.Open("return (context, next) =>");
        w.Line("var http = context.HttpContext;");
        w.Line("var headers = http.Response.Headers;");
        w.Line($"headers.Remove({headerNames}.Vary);");
        w.Line($"headers.Remove({headerNames}.Pragma);");
        w.Open("if (!string.IsNullOrEmpty(profile.VaryByHeader))");
        w.Line("headers.Vary = profile.VaryByHeader;");
        w.Close();
        w.Open("if (profile.VaryByQueryKeys is { Length: > 0 } keys)");
        w.Line("var caching = http.Features.Get<global::Microsoft.AspNetCore.ResponseCaching.IResponseCachingFeature>() ?? throw new global::System.InvalidOperationException(\"[ResponseCache] VaryByQueryKeys needs the response caching middleware (UseResponseCaching()).\");");
        w.Line("caching.VaryByQueryKeys = keys;");
        w.Close();
        w.Line("headers.CacheControl = http.User.Identity?.IsAuthenticated == true ? signedIn : cacheControl;");
        w.Open($"if (profile.Location == {location}.None)");
        w.Line("headers.Pragma = \"no-cache\";");
        w.Close();
        w.Line("return next(context);");
        w.Close(";");
        w.Close();
        w.Line();
    }

    /// <summary>&lt;param&gt; docs become [Description] on the lambda parameter, which ASP.NET's OpenAPI generator reads.</summary>
    private static string DescribeParameter(EndpointParam parameter, System.Xml.Linq.XElement? doc) {
        var text = parameter.DocName is null ? null
            : XmlDocs.Text(doc?.Elements("param").FirstOrDefault(e => (string?)e.Attribute("name") == parameter.DocName));
        return text is null ? parameter.Declaration : $"[global::System.ComponentModel.Description({Literal(text)})] {parameter.Declaration}";
    }

    /// <summary>
    /// &lt;summary&gt; → WithSummary, &lt;remarks&gt; → WithDescription, &lt;returns&gt; → the 200 response's description, and each
    /// &lt;response code="..."&gt; → a documented response: the result type for 2xx, ProblemDetails otherwise.
    /// </summary>
    private static void EmitOpenApi(CodeWriter w, EndpointInfo endpoint, System.Xml.Linq.XElement? doc, bool converted) {
        if (XmlDocs.Text(doc?.Element("summary")) is { } summary) {
            w.Line($"global::Microsoft.AspNetCore.Http.OpenApiRouteHandlerBuilderExtensions.WithSummary(endpoint, {Literal(summary)});");
        }
        if (XmlDocs.Text(doc?.Element("remarks")) is { } remarks) {
            w.Line($"global::Microsoft.AspNetCore.Http.OpenApiRouteHandlerBuilderExtensions.WithDescription(endpoint, {Literal(remarks)});");
        }

        var responses = (doc?.Elements("response") ?? [])
            .Select(e => (Code: int.TryParse((string?)e.Attribute("code"), out var code) ? code : 0, Text: XmlDocs.Text(e)))
            .Where(r => r.Code is >= 100 and <= 599)
            .ToList();

        // A converted endpoint returns IResult, so ASP.NET can't infer its success response: declare it (204 without a value)
        var successCode = converted && endpoint.ResultType is null ? 204 : 200;
        var returns = XmlDocs.Text(doc?.Element("returns"));
        if ((returns is not null || converted) && !responses.Any(r => r.Code == successCode)) {
            responses.Insert(0, (successCode, returns));
        }

        foreach (var (code, text) in responses) {
            var (type, contentType) = code is >= 200 and <= 299
                ? (code == 204 || endpoint.ResultType is null ? (null, null) : (endpoint.ResultType, endpoint.Streams ? "text/event-stream" : "application/json"))
                : ("global::Microsoft.AspNetCore.Mvc.ProblemDetails", "application/problem+json");
            var metadata = type is null
                ? $"new global::Microsoft.AspNetCore.Mvc.ProducesResponseTypeAttribute({code})"
                : $"new global::Microsoft.AspNetCore.Mvc.ProducesResponseTypeAttribute(typeof({type}), {code}, {Literal(contentType!)})";
            if (text is not null) {
                metadata += $" {{ Description = {Literal(text)} }}";
            }

            w.Line($"global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.WithMetadata(endpoint, {metadata});");
        }
    }

    private static void EmitDecoratorMethod(CodeWriter w, ServerMethod method, string metadata) {
        var m = method.Shape;
        var access = m.Access;
        var signature = m.Signature;
        var call = $"this._inner.{m.Name}{m.TypeParameters}({m.Arguments})";

        if (m.Await == AwaitKind.None || m.ByRef) {
            // NTBC0006 (or NTBC0005 for by-reference parameters, which an async method can't have) is reported for this method; fail closed rather than skipping authorization
            w.Line($"{access}{signature} => throw new global::System.NotSupportedException(\"NT.Blazor.Contracts requires async methods without by-reference parameters.\");");
            return;
        }

        w.Open($"{access}async {signature}");
        if (method.Failure is not null) {
            // Result-returning methods report a denied call as a failed result, the same shape the HTTP client returns
            w.Line($"var __access = await __authorizer.AuthorizeAsync({metadata});");
            var argument = method.FailureTakesAccess ? "__access" : "global::NT.Blazor.Contracts.ContractAuthorizerExtensions.CreateException(__access)";
            w.Line($"if (__access != global::NT.Blazor.Contracts.ContractAccess.Allowed) return {method.Failure}({argument});");
        }
        else {
            w.Line($"await global::NT.Blazor.Contracts.ContractAuthorizerExtensions.EnsureAuthorizedAsync(__authorizer, {metadata});");
        }
        // No ConfigureAwait(false) here: the decorator must be transparent, so the implementation runs on the
        // caller's (circuit's) synchronization context exactly as a direct call would. The authorizer itself uses
        // ConfigureAwait(false) internally; this await resumes on the captured context before calling _inner.
        w.Line($"{(m.ReturnsValue ? "return " : "")}await {call};");
        w.Close();
    }
}