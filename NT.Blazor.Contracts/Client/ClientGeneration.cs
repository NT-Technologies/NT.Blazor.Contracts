using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

internal static class ClientGeneration {
    private const string _contractResponses = "global::NT.Blazor.Contracts.ContractResponses";
    private const string _contractHttp = "global::NT.Blazor.Contracts.ContractHttp";
    private const string _headersAttribute = "NT.Blazor.Contracts.NTHeadersAttribute";

    public static ClientModel Build(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken) {
        var type = (INamedTypeSymbol)context.TargetSymbol;
        var syntax = (ClassDeclarationSyntax)context.TargetNode;
        var location = syntax.Identifier.GetLocation();
        var ns = Namespace(type);
        var diagnostics = new List<DiagnosticInfo>();

        ClientModel Invalid() => new(ns, type.Name, null, false, null, EquatableArray<ClientMethod>.Empty,
            new EquatableArray<DiagnosticInfo>([.. diagnostics]), false);

        if (!IsFirstAttributed(context)) {
            return Invalid();
        }
        if (!syntax.Modifiers.Any(SyntaxKind.PartialKeyword)) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.MustBePartial, location, type.Name));
            return Invalid();
        }
        if (!IsSupportedClass(type)) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.UnsupportedClass, location, type.Name));
            return Invalid();
        }

        var contract = ResolveContract(type, context.Attributes[0], out var error);
        if (contract is null) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NoContract, location, type.Name, error));
            return Invalid();
        }

        return Build(contract, type, ns, type.Name, context.SemanticModel.Compilation, location, diagnostics, cancellationToken);
    }

    /// <summary>
    ///     A client for each contract in a referenced project that this project can see, so client projects (NTContractsGenerateClients) need no
    ///     [GenerateHttpClient] class unless they customise one. Base interfaces of other contracts get none, as with [GenerateHttpClient].
    /// </summary>
    public static EquatableArray<ClientModel> Defaults(Compilation compilation, CancellationToken cancellationToken) {
        var contracts = compilation.SourceModule.ReferencedAssemblySymbols
            .Where(a => a.Modules.Any(m => m.ReferencedAssemblies.Any(r => r.Name == "NT.Blazor.Contracts.Abstractions")))
            .SelectMany(a => TopLevelTypes(a.GlobalNamespace))
            .Where(t => t.TypeKind == TypeKind.Interface && !t.IsGenericType && HasRoutes(t) && compilation.IsSymbolAccessibleWithin(t, compilation.Assembly))
            .ToList();

        return new([.. contracts
            .Where(c => !contracts.Any(other => other.AllInterfaces.Contains(c, SymbolEqualityComparer.Default)))
            .Select(c => Build(c, null, Namespace(c), (c.Name.Length > 1 && c.Name[0] == 'I' && char.IsUpper(c.Name[1]) ? c.Name.Substring(1) : c.Name) + "Client",
                compilation, Location.None, [], cancellationToken))]);
    }

    private static IEnumerable<INamedTypeSymbol> TopLevelTypes(INamespaceSymbol ns) => ns.GetTypeMembers().Concat(ns.GetNamespaceMembers().SelectMany(TopLevelTypes));

    /// <summary>The client for a contract: <paramref name="type"/> is the [GenerateHttpClient] class, or null for a default client.</summary>
    private static ClientModel Build(INamedTypeSymbol contract, INamedTypeSymbol? type, string? ns, string className, Compilation compilation, Location location, List<DiagnosticInfo> diagnostics, CancellationToken cancellationToken) {
        var converters = Converters.Registered(compilation);
        var methods = new List<ClientMethod>();
        foreach (var method in ContractMethods(contract)) {
            cancellationToken.ThrowIfCancellationRequested();

            var displayName = $"{method.ContainingType.Name}.{method.Name}";
            // Anything you wrote yourself (in this or another part of the partial class, or a base class) wins
            var implemented = type?.FindImplementationForInterfaceMember(method) is not null;
            var (converter, takesTask, response) = ChooseConverter(method, converters, displayName, location, diagnostics);
            var transport = BuildTransport(contract, method, response, displayName, location, diagnostics, out var reason);

            if (transport is null && !implemented) {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.ClientMissingHttpAttribute, location, displayName, reason!));
            }
            methods.Add(new ClientMethod(Shape(method), transport, converter, takesTask, implemented));
        }

        // A primary constructor can't assign _api, so its HttpClient parameter initializes it; a constructor you write calls CreateApi
        var primary = type?.InstanceConstructors.FirstOrDefault(c => c.DeclaringSyntaxReferences.Any(r => r.GetSyntax(cancellationToken) is TypeDeclarationSyntax));
        var primaryHttpClient = primary?.Parameters.FirstOrDefault(p => p.Type.ToDisplayString() == "System.Net.Http.HttpClient")?.Name;
        if (primary is not null && primaryHttpClient is null) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.PrimaryConstructorWithoutHttpClient, location, className));
        }

        return new ClientModel(ns, className, ContractGeneration.Build(contract, location), type?.InstanceConstructors.All(c => c.IsImplicitlyDeclared) ?? true, primaryHttpClient,
            new EquatableArray<ClientMethod>([.. methods]),
            new EquatableArray<DiagnosticInfo>([.. diagnostics]), true, type is null);
    }

    /// <summary>
    /// Picks how the transport's response becomes the contract's return type, and so what the transport returns: responses
    /// (IContractResponse, HttpResponseMessage) pass through; otherwise a registered converter, or the default (content, or success). Null response when the
    /// contract's return type can't come from HTTP.
    /// </summary>
    private static (string? Converter, bool TakesTask, Response? Response) ChooseConverter(IMethodSymbol method, ImmutableArray<IMethodSymbol> converters, string displayName, Location location, List<DiagnosticInfo> diagnostics) {
        var awaitKind = GetAwaitKind(method.ReturnType);
        if (awaitKind == AwaitKind.None) {
            return (null, false, null);
        }

        var result = awaitKind is AwaitKind.TaskOfT or AwaitKind.ValueTaskOfT ? ((INamedTypeSymbol)method.ReturnType).TypeArguments[0] : null;
        if (result is not null && (Converters.IsContractResponse(result) || result.ToDisplayString() == "System.Net.Http.HttpResponseMessage")) {
            return (null, false, Response.For(result));
        }

        if (Converters.FindClient(converters, result, out var ambiguous) is { } match) {
            if (ambiguous) {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.AmbiguousConverter, location, displayName, match.Method.ContainingType.Name + "." + match.Method.Name));
            }
            return (match.Call, match.TakesTask, Response.For(match.Input));
        }

        return result is null
            ? ($"{_contractResponses}.EnsureSuccessAsync", true, Response.Api(null))
            : ($"{_contractResponses}.ContentAsync<{Fqn(result)}>", true, Response.Api(result));
    }

    /// <summary>What a transport method returns, and the call that sends its request ({0} is the cancellation token).</summary>
    private sealed class Response(string type, string send) {
        public string Type { get; } = type;
        public string Send { get; } = send;

        public static Response Api(ITypeSymbol? content) => content is null
            ? new("global::System.Threading.Tasks.Task<global::NT.Blazor.Contracts.IContractResponse>", $"{_contractHttp}.SendAsync(__client, __request, {{0}})")
            : new($"global::System.Threading.Tasks.Task<global::NT.Blazor.Contracts.IContractResponse<{Fqn(content)}>>", AsyncItem(content) is { } item
                ? $"{_contractHttp}.StreamAsync<{Fqn(item)}>(__client, __request, __json, {{0}})"
                : $"{_contractHttp}.SendAsync<{Fqn(content)}>(__client, __request, __json, {{0}})");

        /// <summary>IContractResponse, IContractResponse&lt;T&gt; or HttpResponseMessage.</summary>
        public static Response For(ITypeSymbol type) => type.OriginalDefinition.ToDisplayString() switch {
            "NT.Blazor.Contracts.IContractResponse<T>" => Api(((INamedTypeSymbol)type).TypeArguments[0]),
            "NT.Blazor.Contracts.IContractResponse" => Api(null),
            _ => new("global::System.Threading.Tasks.Task<global::System.Net.Http.HttpResponseMessage>", "__client.SendAsync(__request, global::System.Net.Http.HttpCompletionOption.ResponseHeadersRead, {0})"),
        };
    }

    /// <summary>
    /// The transport method: the contract's parameters, sent where <see cref="ContractRequest"/> says, to the route with the
    /// API version applied, through <c>ContractHttp</c>.
    /// </summary>
    private static TransportMethod? BuildTransport(INamedTypeSymbol contract, IMethodSymbol method, Response? response, string displayName, Location location, List<DiagnosticInfo> diagnostics, out string? reason) {
        if (ContractRequest.Read(method, out reason) is not { } request) {
            return null;
        }

        if (response is null) {
            reason = "it must return Task or ValueTask";
            return null;
        }
        if (method.IsGenericMethod) {
            reason = "generic methods cannot be sent over HTTP";
            return null;
        }

        var version = ApiVersions.Highest(contract, method);
        if (version is null && ApiVersions.HasVersionPlaceholder(request.Path) && (ApiVersions.IsNeutral(contract) || ApiVersions.IsNeutral(method))) {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NeutralRouteHasVersion, location, displayName));
        }
        var path = version is null ? request.Path : ApiVersions.Apply(request.Path, version);

        // Locals and the client's own names start with "__" so they can't collide with the contract's parameter names (paged methods often take "request")
        var body = new List<string>();
        var query = request.Parameters.Where(p => p.Binding is ContractRequest.Binding.Query or ContractRequest.Binding.QueryObject).ToList();
        if (query.Count > 0) {
            body.Add("var __query = new global::System.Text.StringBuilder();");
        }

        foreach (var p in query) {
            var name = Id(p.Symbol.Name);
            if (p.Binding == ContractRequest.Binding.Query) {
                body.Add(QueryStatement(p.Symbol.Type, p.Name, name));
            }
            else {
                var local = "__" + p.Symbol.Name + "_";
                body.Add($"if ({name} is {{ }} {local}) {{ " + string.Join(" ", ContractRequest.QueryProperties(p.Symbol.Type)
                    .Select(q => QueryStatement(q.Type, q.Name, $"{local}.{Id(q.Name)}"))) + " }");
            }
        }

        // The route, with each placeholder replaced by its escaped argument
        var url = new List<string>();
        var end = 0;
        foreach (System.Text.RegularExpressions.Match placeholder in ContractRequest.Placeholder.Matches(path)) {
            var parameter = request.Parameters.FirstOrDefault(p => p.Binding == ContractRequest.Binding.Route
                && string.Equals(p.Name, placeholder.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase));
            if (parameter is null || placeholder.Value.StartsWith("{*", StringComparison.Ordinal)) {
                reason = parameter is null ? $"route placeholder '{placeholder.Value}' has no matching parameter" : "catch-all route parameters are not supported";
                return null;
            }
            if (placeholder.Index > end) {
                url.Add(Literal(path.Substring(end, placeholder.Index - end)));
            }

            url.Add($"{_contractHttp}.Segment({Id(parameter.Symbol.Name)})");
            end = placeholder.Index + placeholder.Length;
        }
        if (end < path.Length || url.Count == 0) {
            url.Add(Literal(path.Substring(end)));
        }

        if (query.Count > 0) {
            url.Add($"{_contractHttp}.QueryString(__query, {(ContractRequest.Placeholder.Replace(path, "").Contains("?") ? "'&'" : "'?'")})");
        }

        body.Add($"var __request = {_contractHttp}.Request(__client, {Literal(request.Verb)}, {string.Join(" + ", url)}, typeof({Fqn(contract)}), {Literal(method.Name)});");

        // The body first: headers that belong to the content go on it
        foreach (var p in request.Parameters.Where(p => p.Binding == ContractRequest.Binding.Body)) {
            body.Add($"__request.Content = {_contractHttp}.Body({Id(p.Symbol.Name)}, __json);");
        }

        // Or a multipart form: file parts, form fields and JSON fields
        var form = request.Parameters.Where(p => p.Binding is ContractRequest.Binding.File or ContractRequest.Binding.Form or ContractRequest.Binding.FormJson).ToList();
        if (form.Count > 0) {
            body.Add("var __form = new global::System.Net.Http.MultipartFormDataContent();");
            foreach (var p in form) {
                if (p.Binding == ContractRequest.Binding.File && p.FileName is null) {
                    diagnostics.Add(DiagnosticInfo.Create(Diagnostics.FileWithoutName, location, displayName, p.Symbol.Name));
                }

                body.Add(p.Binding == ContractRequest.Binding.FormJson ? $"{_contractHttp}.FormJson(__form, {Literal(p.Name)}, {Id(p.Symbol.Name)}, __json);"
                    : p.Binding == ContractRequest.Binding.Form ? $"{_contractHttp}.{(CollectionElement(p.Symbol.Type) is null ? "Form" : "FormAll")}(__form, {Literal(p.Name)}, {Id(p.Symbol.Name)});"
                    : $"{_contractHttp}.{(CollectionElement(p.Symbol.Type) is null ? "File" : "Files")}(__form, {Literal(p.Name)}, {Id(p.Symbol.Name)}, {Id(p.ContentType!.Name)}, {(p.FileName is null ? "null" : Id(p.FileName.Name))});");
            }
            body.Add("__request.Content = __form;");
        }

        // [NTHeaders("Name: value")] on the interface, then on the method, then [NTHeader] parameters
        var fixedHeaders = method.ContainingType.GetAttributes().Concat(method.GetAttributes())
            .Where(a => a.AttributeClass?.ToDisplayString() == _headersAttribute)
            .SelectMany(a => a.ConstructorArguments.SelectMany(c => c.Kind == TypedConstantKind.Array ? c.Values : ImmutableArray.Create(c)))
            .Select(c => (c.Value as string)?.Split([':'], 2))
            .Where(h => h is { Length: 2 } && h[0].Length > 0);
        foreach (var header in fixedHeaders) {
            body.Add($"{_contractHttp}.Header(__request, {Literal(header![0].Trim())}, {Literal(header[1].Trim())});");
        }
        foreach (var p in request.Parameters.Where(p => p.Binding == ContractRequest.Binding.Header)) {
            body.Add($"{_contractHttp}.Header(__request, {Literal(p.Name)}, {Id(p.Symbol.Name)});");
        }

        var cancellation = request.Parameters.FirstOrDefault(p => p.Binding == ContractRequest.Binding.CancellationToken);
        body.Add("return " + string.Format(response.Send, cancellation is null ? "global::System.Threading.CancellationToken.None" : Id(cancellation.Symbol.Name)) + ";");

        return new TransportMethod(response.Type, Parameters(method, true), new EquatableArray<string>([.. body]));
    }

    private static string QueryStatement(ITypeSymbol type, string key, string value) =>
        $"{_contractHttp}.{(CollectionElement(type) is null ? "Query" : "QueryAll")}(__query, {Literal(key)}, {value});";

    public static void Emit(SourceProductionContext context, ClientModel model) {
        if (!model.IsValid) {
            return;
        }

        var w = new CodeWriter().Header(model.Namespace);
        if (model.IsDefault) {
            w.Line($"/// <summary>The HTTP client for <see cref=\"{model.Contract!.ContractType}\"/>. To customise it, declare a [GenerateHttpClient] partial class that implements the contract.</summary>");
        }
        w.Open(model.IsDefault ? $"internal sealed partial class {model.ClassName} : {model.Contract!.ContractType}" : $"partial class {model.ClassName}");

        w.Line("private static readonly global::System.Text.Json.JsonSerializerOptions __json = CreateJsonOptions();").Line();
        w.Line("/// <summary>The contract's routes over HTTP, returning <see cref=\"global::NT.Blazor.Contracts.IContractResponse\"/>s. Use it in methods you implement yourself.</summary>");
        w.Line(model.PrimaryHttpClient is null ? "private readonly Transport _api;" : $"private readonly Transport _api = CreateApi(@{model.PrimaryHttpClient});").Line();

        if (model.GenerateConstructor) {
            w.Line("/// <summary>Register with <c>services.AddHttpClient&lt;TContract, TClient&gt;(...)</c> so the HttpClient is configured.</summary>");
            w.Open($"public {model.ClassName}(global::System.Net.Http.HttpClient httpClient)");
            w.Line("_api = CreateApi(httpClient);");
            w.Close().Line();
        }

        w.Line("/// <summary>Optional: implement this partial method to customise JSON, e.g. <c>options.TypeInfoResolverChain.Insert(0, MyJsonContext.Default)</c> for trimming.</summary>");
        w.Line("static partial void ConfigureJson(global::System.Text.Json.JsonSerializerOptions options);").Line();

        w.Line("/// <summary>The web defaults, which the endpoints use too, plus <see cref=\"ConfigureJson\"/>.</summary>");
        w.Open("private static global::System.Text.Json.JsonSerializerOptions CreateJsonOptions()");
        w.Line("var options = new global::System.Text.Json.JsonSerializerOptions(global::System.Text.Json.JsonSerializerDefaults.Web);");
        w.Line("ConfigureJson(options);");
        w.Line($"return {_contractHttp}.WithDefaultResolver(options);");
        w.Close().Line();

        w.Line("/// <summary>Creates the transport. Call it from your own constructor if you declare one (a primary constructor's HttpClient parameter is used for you).</summary>");
        w.Line("private static Transport CreateApi(global::System.Net.Http.HttpClient httpClient) => new Transport(httpClient);");

        foreach (var method in model.Methods.Where(m => !m.Implemented)) {
            w.Line();
            EmitForward(w, method);
        }

        w.Line();
        w.Line("/// <summary>");
        w.Line("/// The contract's methods over HTTP, returning responses the client converts to the contract's return types. Requests");
        w.Line("/// are built here at compile time, without reflection.");
        w.Line("/// </summary>");
        w.Open("private sealed class Transport(global::System.Net.Http.HttpClient __client)");
        var first = true;
        foreach (var method in model.Methods.Where(m => m.Transport is not null)) {
            if (!first) {
                w.Line();
            }

            first = false;
            var transport = method.Transport!;
            w.Open($"public {transport.ReturnType} {method.Shape.Name}{method.Shape.TypeParameters}({transport.Parameters})");
            foreach (var line in transport.Body) {
                w.Line(line);
            }

            w.Close();
        }

        context.AddSource(HintName(model.Namespace, model.ClassName, "HttpClient"), w.ToString());
    }

    /// <summary>One AddNTContracts call that registers every [GenerateHttpClient] class as a typed HttpClient, with the antiforgery handler in Blazor apps.</summary>
    public static void EmitRegistration(SourceProductionContext context, ImmutableArray<ClientModel> models, bool antiforgery) {
        if (models.IsEmpty) {
            return;
        }

        var w = new CodeWriter().Header("NT.Blazor.Contracts");

        w.Line("/// <summary>Settings applied to every generated HTTP client.</summary>");
        w.Open("internal sealed class NTContractsClientOptions");
        w.Line("/// <summary>Base address for every client, usually <c>builder.HostEnvironment.BaseAddress</c>.</summary>");
        w.Line("public global::System.Uri? BaseAddress { get; set; }").Line();
        w.Line("/// <summary>Runs once per client, e.g. to add message handlers or resilience.</summary>");
        w.Line("public global::System.Action<global::Microsoft.Extensions.DependencyInjection.IHttpClientBuilder>? ConfigureHttpClient { get; set; }");
        w.Close().Line();

        if (antiforgery) {
            EmitAntiforgeryHandler(w);
        }

        w.Open("internal static class NTContractsClientExtensions");
        w.Line("/// <summary>");
        w.Line("/// Registers every [GenerateHttpClient] class as the typed HttpClient for its contract, plus");
        w.Line("/// IContractAuthorizer&lt;TContract&gt; for the generated CanXAsync() permission checks.");
        w.Line("/// </summary>");
        w.Open("public static global::Microsoft.Extensions.DependencyInjection.IServiceCollection AddNTContracts(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services, global::System.Action<global::NT.Blazor.Contracts.NTContractsClientOptions> configure)");
        w.Line("var options = new global::NT.Blazor.Contracts.NTContractsClientOptions();");
        w.Line("configure(options);");
        w.Line("void ConfigureClient(global::System.Net.Http.HttpClient client) => client.BaseAddress = options.BaseAddress;");
        w.Open("void Add(global::Microsoft.Extensions.DependencyInjection.IHttpClientBuilder client)");
        if (antiforgery) {
            w.Line("// The page's antiforgery token, for the endpoints that check it in apps that call UseAntiforgery(); a singleton in WebAssembly");
            w.Line("global::Microsoft.Extensions.DependencyInjection.HttpClientBuilderExtensions.AddHttpMessageHandler(client, provider => new global::NT.Blazor.Contracts.ContractAntiforgeryHandler(");
            w.Line("    global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetService<global::Microsoft.AspNetCore.Components.Forms.AntiforgeryStateProvider>(provider)));");
        }
        w.Line("options.ConfigureHttpClient?.Invoke(client);");
        w.Close();
        w.Line("global::Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped(services, typeof(global::NT.Blazor.Contracts.IContractAuthorizer<>), typeof(global::NT.Blazor.Contracts.ContractAuthorizer<>));");
        foreach (var model in models) {
            w.Line($"Add(global::Microsoft.Extensions.DependencyInjection.HttpClientFactoryServiceCollectionExtensions.AddHttpClient<{model.Contract!.ContractType}, {Qualified(model.Namespace, model.ClassName)}>(services, ConfigureClient));");
        }
        w.Line("return services;");

        context.AddSource("NT.Blazor.Contracts.Client.g.cs", w.ToString());
    }

    private static void EmitAntiforgeryHandler(CodeWriter w) {
        w.Line("/// <summary>");
        w.Line("/// Adds the page's antiforgery token to the requests a cross-site HTML form could also send, which generated endpoints check in apps that call <c>UseAntiforgery()</c>:");
        w.Line("/// a form field in multipart requests, and the <c>RequestVerificationToken</c> header (ASP.NET's default <c>AntiforgeryOptions.HeaderName</c>) on a POST with no body.");
        w.Line("/// JSON requests need none. Without a token (a standalone WebAssembly app) requests go unchanged.");
        w.Line("/// </summary>");
        w.Open("internal sealed class ContractAntiforgeryHandler(global::Microsoft.AspNetCore.Components.Forms.AntiforgeryStateProvider? _antiforgery) : global::System.Net.Http.DelegatingHandler");
        w.Open("protected override global::System.Threading.Tasks.Task<global::System.Net.Http.HttpResponseMessage> SendAsync(global::System.Net.Http.HttpRequestMessage request, global::System.Threading.CancellationToken cancellationToken)");
        w.Open("if (request.Content is global::System.Net.Http.MultipartFormDataContent form && _antiforgery?.GetAntiforgeryToken() is { } token)");
        w.Line("form.Add(new global::System.Net.Http.StringContent(token.Value), token.FormFieldName);");
        w.Close();
        w.Open("else if (request.Content is null && request.Method == global::System.Net.Http.HttpMethod.Post && _antiforgery?.GetAntiforgeryToken() is { } header)");
        w.Line("request.Headers.Add(\"RequestVerificationToken\", header.Value);");
        w.Close();
        w.Line("return base.SendAsync(request, cancellationToken);");
        w.Close();
        w.Close().Line();
    }

    private static void EmitForward(CodeWriter w, ClientMethod method) {
        var m = method.Shape;
        var access = m.Access;
        var signature = m.Signature;

        if (method.Transport is null) {
            w.Line($"{access}{signature} => throw new global::System.NotSupportedException({Literal($"'{m.Name}' can't be sent over HTTP; see warning NTBC0004.")});");
            return;
        }

        var call = $"this._api.{m.Name}{m.TypeParameters}({m.Arguments})";
        var isValueTask = m.Await is AwaitKind.ValueTask or AwaitKind.ValueTaskOfT;
        var returns = m.ReturnsValue ? "return " : "";

        // Hand the task straight over when no await is needed
        if (!isValueTask && (method.Converter is null || method.ConverterTakesTask)) {
            w.Line($"{access}{signature} => {(method.Converter is null ? call : $"{method.Converter}({call})")};");
            return;
        }

        var body = method.Converter is null ? $"await {call}.ConfigureAwait(false)"
            : method.ConverterTakesTask ? $"await {method.Converter}({call}).ConfigureAwait(false)"
            : $"{method.Converter}(await {call}.ConfigureAwait(false))";
        w.Open($"{access}async {signature}");
        w.Line($"{returns}{body};");
        w.Close();
    }
}