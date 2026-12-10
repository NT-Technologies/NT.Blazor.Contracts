using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;
using static NT.Blazor.Contracts.Generator.SymbolHelpers;

namespace NT.Blazor.Contracts.Generator;

/// <summary>
///     Attributes on a [GenerateEndpoints] class and its methods, carried to the generated endpoints as a controller would apply them: endpoint metadata ([EnableRateLimiting],
///     [RequestSizeLimit], [Tags], [EndpointSummary], [OutputCache] ...) as metadata, and the MVC filters minimal APIs have an equivalent for ([FeatureGate], [ResponseCache]).
/// </summary>
internal static class EndpointAttributes {
    public const string ResponseCacheFilter = "ResponseCacheFilter";

    private const string _endpointName = "Microsoft.AspNetCore.Routing.EndpointNameAttribute";
    private const string _featureGate = "Microsoft.FeatureManagement.Mvc.FeatureGateAttribute";
    private const string _featureGateExtensions = "Microsoft.FeatureManagement.AspNetCore.FeatureGateEndpointFilterExtensions";
    private const string _responseCache = "Microsoft.AspNetCore.Mvc.ResponseCacheAttribute";

    // Controller routing and conventions, which the contract's routes replace
    private static readonly string[] _controllerOnly = [
        "Microsoft.AspNetCore.Mvc.Routing.IRouteTemplateProvider", "Microsoft.AspNetCore.Mvc.Routing.IActionHttpMethodProvider", "Microsoft.AspNetCore.Mvc.Infrastructure.IApiBehaviorMetadata",
    ];

    // Filters run only in the MVC pipeline
    private static readonly string[] _filters = [
        "IActionFilter", "IAsyncActionFilter", "IResultFilter", "IAsyncResultFilter", "IResourceFilter", "IAsyncResourceFilter", "IExceptionFilter", "IAsyncExceptionFilter",
        "IAuthorizationFilter", "IAsyncAuthorizationFilter", "IFilterFactory",
    ];

    /// <summary>
    ///     The convention statements for the symbol's attributes, in declaration order (later metadata wins, so a method's attributes override its class's). An MVC filter with no
    ///     endpoint equivalent is reported as NTBC0016 instead.
    /// </summary>
    public static List<string> Conventions(ISymbol symbol, string displayName, Compilation compilation, List<DiagnosticInfo> diagnostics) {
        var conventions = new List<string>();
        foreach (var attribute in symbol.GetAttributes()) {
            if (attribute.AttributeClass is not { TypeKind: not TypeKind.Error } type || IsSkipped(attribute, type)) {
                continue;
            }

            if (InheritsFrom(type, _featureGate) && compilation.GetTypeByMetadataName(_featureGateExtensions) is not null) {
                conventions.Add($"{{ var gate = {ContractGeneration.AttributeSource(attribute)}; global::{_featureGateExtensions}.WithFeatureGate(endpoint, gate.RequirementType, gate.Negate, global::System.Linq.Enumerable.ToArray(gate.Features)); }}");
            }
            else if (InheritsFrom(type, _responseCache)) {
                conventions.Add($"global::Microsoft.AspNetCore.Http.EndpointFilterExtensions.AddEndpointFilter(endpoint, {ResponseCacheFilter}({ContractGeneration.AttributeSource(attribute)}, endpoints.ServiceProvider));");
            }
            else if (IsFilterOnly(type)) {
                var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? symbol.Locations.FirstOrDefault();
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.FilterIgnored, location, type.Name, displayName));
            }
            else {
                conventions.Add($"global::Microsoft.AspNetCore.Builder.RoutingEndpointConventionBuilderExtensions.WithMetadata(endpoint, {ContractGeneration.AttributeSource(attribute)});");
            }
        }

        return conventions;
    }

    /// <summary>[EndpointName] on the implementation method, which names the endpoint instead of the contract.</summary>
    public static string? Name(IMethodSymbol? implementation) =>
        implementation?.GetAttributes().FirstOrDefault(a => InheritsFrom(a.AttributeClass, _endpointName))?.ConstructorArguments.FirstOrDefault().Value as string;

    /// <summary>Whether [Tags] (or other tags metadata) replaces the default tag, the class name.</summary>
    public static bool HasTags(ISymbol? symbol) => symbol?.GetAttributes().Any(a => Implements(a, "Microsoft.AspNetCore.Http.Metadata.ITagsMetadata")) == true;

    /// <summary>
    ///     Attributes handled elsewhere (authorization, versions, the endpoint name, this library's own), compiler and framework annotations, and controller routing.
    /// </summary>
    private static bool IsSkipped(AttributeData attribute, INamedTypeSymbol type) {
        var ns = type.ContainingNamespace?.ToDisplayString() ?? "";
        return ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal) || ns.StartsWith("NT.Blazor.Contracts", StringComparison.Ordinal) || ns.StartsWith("Asp.Versioning", StringComparison.Ordinal)
            || IsAuthorizationAttribute(attribute) || InheritsFrom(type, _endpointName) || InheritsFrom(type, "Microsoft.AspNetCore.Mvc.NonActionAttribute")
            || _controllerOnly.Any(i => Implements(attribute, i));
    }

    /// <summary>
    ///     An MVC filter that carries no endpoint metadata, so a minimal API endpoint would ignore it ([ProducesResponseType] and [Consumes] are filters and metadata), or MVC's
    ///     antiforgery policy ([IgnoreAntiforgeryToken]), which endpoints don't read: [RequireAntiforgeryToken(false)] is their opt-out.
    /// </summary>
    private static bool IsFilterOnly(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(i => (i.ContainingNamespace?.ToDisplayString() == "Microsoft.AspNetCore.Mvc.Filters" && _filters.Contains(i.Name)) || i.ToDisplayString() == "Microsoft.AspNetCore.Mvc.ViewFeatures.IAntiforgeryPolicy")
        && !type.AllInterfaces.Any(i => i.ContainingNamespace?.ToDisplayString() is "Microsoft.AspNetCore.Http.Metadata" or "Microsoft.AspNetCore.Mvc.ApiExplorer");
}